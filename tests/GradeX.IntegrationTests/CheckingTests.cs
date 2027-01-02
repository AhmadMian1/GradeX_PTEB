using System.Text.Json;
using GradeX.Application.Common;
using GradeX.Domain.Auditing;
using GradeX.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using static System.Net.HttpStatusCode;

namespace GradeX.IntegrationTests;

/// <summary>The three-step, roll-number-driven checking flow and the approval of its marks (user decisions, 2026-12-30).</summary>
[Collection("api")]
public class CheckingTests(ApiFixture api) : ApiTest(api)
{
    private static async Task<JsonElement> OkJsonAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {body}");
        return body.Length == 0 ? default : JsonDocument.Parse(body).RootElement;
    }

    private static async Task RefusedAsync(Task<HttpResponseMessage> request, System.Net.HttpStatusCode status, string because)
    {
        var response = await request;
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(status == response.StatusCode, $"{response.StatusCode}: {body}");
        Assert.Contains(because, body);
    }

    private static Task<HttpResponseMessage> PostFile(ApiUser user, string url, byte[] content, string name, params (string Key, string Value)[] fields)
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(content), "file", name } };
        foreach (var (key, value) in fields) form.Add(new StringContent(value), key);
        return user.Http.PostAsync(url, form);
    }

    private static Task<HttpResponseMessage> PostPages(ApiUser user, int id, params (byte[] Content, string Name)[] files)
    {
        var form = new MultipartFormDataContent();
        foreach (var (content, name) in files) form.Add(new ByteArrayContent(content), "files", name);
        return user.Http.PostAsync($"/api/workflow/answer-pages/{id}", form);
    }

    private static string RowVersion(JsonElement e) => e.GetProperty("rowVersion").GetString()!;
    private static string Status(JsonElement e) => e.GetProperty("status").GetString()!;

    /// <summary>Step 1: scans a front page and confirms it with clean details. Returns the answer book opened for it.</summary>
    private static async Task<JsonElement> StartAsync(ApiUser user, string barcode, string roll, string subject, string subjectName = "Checking Test")
    {
        var scan = await OkJsonAsync(PostFile(user, "/api/workflow/front-page", AnswerBookScan.CoverJpeg(new AnswerBookContent(Barcode: barcode, RollNumber: roll)), "front.jpg"));
        var values = new Dictionary<string, string?>
        {
            ["barcode"] = barcode, ["serialNumber"] = barcode, ["rollNumber"] = roll, ["rollNumberInWords"] = null, ["examDate"] = "15/06/2026", ["paperType"] = "A",
            ["subjectCode"] = subject, ["subjectName"] = subjectName, ["examinationName"] = "DAE Annual 2026", ["candidateName"] = null,
            ["candidateSignature"] = "Present", ["superintendentSignature"] = "Present"
        };
        var body = new
        {
            fields = scan.GetProperty("fields").EnumerateArray().Select(f =>
            {
                var name = f.GetProperty("field").GetString()!;
                return new { field = name, value = values.TryGetValue(name, out var v) ? v : f.GetProperty("value").GetString(), @checked = true };
            }),
            sameRollAndSubjectAccepted = false, rowVersion = RowVersion(scan)
        };
        return await OkJsonAsync(user.PostAsync($"/api/workflow/front-page/{scan.GetProperty("id").GetInt32()}/confirm", body));
    }

    private static async Task<JsonElement> WaitForAsync(ApiUser user, string url, params string[] whileStatus)
    {
        for (var i = 0; i < 300; i++)
        {
            var item = await OkJsonAsync(user.GetAsync(url));
            if (!whileStatus.Contains(Status(item))) return item;
            await Task.Delay(200);
        }
        throw new TimeoutException($"{url} did not finish in time.");
    }

    /// <summary>Step 2: uploads the sample paper for a subject and confirms every question it read.</summary>
    private static async Task<JsonElement> ReadyPaperAsync(ApiUser user, string subject)
    {
        var uploaded = await OkJsonAsync(PostFile(user, $"/api/workflow/question-paper/{subject}", Uploads.UniqueSample(), "paper.pdf", ("examinationName", "DAE Annual 2026")));
        var paper = await WaitForAsync(user, $"/api/workflow/question-papers/{uploaded.GetProperty("id").GetInt32()}", "reading");
        Assert.True(Status(paper) == "review", paper.GetProperty("readError").ToString());
        var questions = paper.GetProperty("questions").EnumerateArray().Select(q => new
        {
            id = q.GetProperty("id").GetInt32(), text = q.GetProperty("text").GetString(),
            marks = q.GetProperty("marks").GetDecimal() is > 0 and var m ? m : 5m, @checked = true
        }).ToList();
        Assert.NotEmpty(questions);
        return await OkJsonAsync(user.PostAsync($"/api/workflow/question-papers/{paper.GetProperty("id").GetInt32()}/confirm",
            new { questions, instructions = (string?)null, rowVersion = RowVersion(paper) }));
    }

    private static byte[] InsidePages(string roll, int count) =>
        AnswerBookScan.AnswerPagesPdf([new AnswerBookContent(RollNumber: roll, WrittenInsidePages: count, BlankInsidePages: 0)], Enumerable.Range(1, count).Select(p => (0, p)));

    /// <summary>Makes the test AI answer for one subject: the first question answered on the first page sent, worth the given marks.</summary>
    private void AnswerFirstQuestion(string subject, decimal marks)
    {
        Api.Evaluator.Readings[subject] = r => new ReadingResult("Test evaluator", [new ReadResult("Q1", [r.Pages[0].Number], "A written answer.", 0.95, 0.95, null)], 10, 5);
        Api.Evaluator.Markings[subject] = r => new MarkingResult("Test evaluator", [new MarkResult("Q1", [new CriterionMark(1, marks, "Mostly right.")], 0.9, "Shows the idea.", "Add an example.", null)], 10, 5);
    }

    [Fact]
    public async Task An_answer_book_is_checked_by_roll_number_in_three_steps_and_approved_by_a_second_person()
    {
        var examAdmin = await Api.CreateNewExamAdminAsync("chk.flow");
        const string subject = "CHK-101", roll = "590011", barcode = "550000101";

        // Step 1: the confirmed front page opens one answer book, keyed by roll number and subject code.
        var book = await StartAsync(examAdmin, barcode, roll, subject);
        var id = book.GetProperty("id").GetInt32();
        Assert.Equal((roll, subject, "draft"), (book.GetProperty("rollNumber").GetString(), book.GetProperty("subjectCode").GetString(), Status(book)));
        Assert.Equal(JsonValueKind.Null, book.GetProperty("questionPaper").ValueKind);
        Assert.Contains("inside answer pages first", book.GetProperty("sendBlocker").GetString());
        await RefusedAsync(examAdmin.PostAsync($"/api/workflow/front-page/{book.GetProperty("frontPageId").GetInt32()}/start"), Conflict, "already has an open answer book");
        // The front page leads back to its open answer book.
        Assert.Equal(id, (await OkJsonAsync(examAdmin.GetAsync($"/api/workflow/front-page/{book.GetProperty("frontPageId").GetInt32()}/submission"))).GetProperty("id").GetInt32());

        // Step 2: the question paper is read on the server; only a person makes it the reference.
        Assert.Equal(NoContent, (await examAdmin.GetAsync($"/api/workflow/question-paper/{subject}?examinationName=DAE%20Annual%202026")).StatusCode);
        var paper = await ReadyPaperAsync(examAdmin, subject);
        Assert.Equal("ready", Status(paper));
        await RefusedAsync(PostFile(examAdmin, $"/api/workflow/question-paper/{subject}", Uploads.UniqueSample(), "paper.pdf", ("examinationName", "DAE Annual 2026")),
            Conflict, "already has a question paper");
        book = await OkJsonAsync(examAdmin.GetAsync($"/api/workflow/submissions/{id}"));
        Assert.Equal(paper.GetProperty("id").GetInt32(), book.GetProperty("questionPaper").GetProperty("id").GetInt32());

        // Step 3: inside pages only, numbered from 2, reordered and one removed. A front page is never taken among them.
        await RefusedAsync(PostPages(examAdmin, id, (AnswerBookScan.FirstPagesPdf(new AnswerBookContent(RollNumber: roll)), "cover.pdf")), UnprocessableEntity, "looks like a front page");
        book = await OkJsonAsync(PostPages(examAdmin, id, (InsidePages(roll, 3), "pages.pdf")));
        var pages = book.GetProperty("pages").EnumerateArray().Select(p => (Id: p.GetProperty("id").GetInt32(), Number: p.GetProperty("pageNumber").GetInt32())).ToList();
        Assert.Equal([2, 3, 4], pages.Select(p => p.Number));
        await RefusedAsync(PostPages(examAdmin, id, (InsidePages(roll, 3), "pages.pdf")), Conflict, "already in this answer book");
        book = await OkJsonAsync(examAdmin.PutAsync($"/api/workflow/submissions/{id}/pages/order", new { pageIds = pages.Select(p => p.Id).Reverse(), rowVersion = RowVersion(book) }));
        Assert.Equal(pages[2].Id, book.GetProperty("pages")[0].GetProperty("id").GetInt32());
        book = await OkJsonAsync(examAdmin.PostAsync($"/api/workflow/submissions/{id}/pages/{pages[1].Id}/delete", new { rowVersion = RowVersion(book) }));
        Assert.Equal([2, 3], book.GetProperty("pages").EnumerateArray().Select(p => p.GetProperty("pageNumber").GetInt32()));
        Assert.Equal(OK, (await examAdmin.GetAsync($"/api/workflow/submissions/{id}/pages/{pages[0].Id}/image?thumbnail=true")).StatusCode);
        Assert.True(book.GetProperty("canSend").GetBoolean());

        // Save & Send to AI checking: only the inside pages and the questions leave the server.
        var aiSubject = $"{subject} Checking Test";
        AnswerFirstQuestion(aiSubject, 1);
        book = await OkJsonAsync(examAdmin.PostAsync($"/api/workflow/submissions/{id}/send", new { rowVersion = RowVersion(book) }));
        var number = book.GetProperty("number").GetString()!;
        await RefusedAsync(PostPages(examAdmin, id, (InsidePages(roll, 1), "late.pdf")), UnprocessableEntity, "AI");
        book = await WaitForAsync(examAdmin, $"/api/workflow/submissions/{id}", "queued", "evaluating");
        Assert.True(Status(book) == "marked", book.GetProperty("aiError").ToString());

        var reading = Api.Evaluator.ReadingRequests.Last(r => r.Subject == aiSubject);
        var marking = Api.Evaluator.MarkingRequests.Last(r => r.Subject == aiSubject);
        Assert.Equal([2, 3], reading.Pages.Select(p => p.Number));
        Assert.True(marking.WithoutKey);
        Assert.All(marking.Questions, q => Assert.Null(q.ModelAnswer));
        var sent = JsonSerializer.Serialize(new { reading.Subject, reading.PaperInstructions, reading.Questions, marking.Answers, marking.RubricInstructions });
        foreach (var secret in new[] { roll, barcode, number }) Assert.DoesNotContain(secret, sent);

        // The Exam Admin checks each question; a changed mark needs a reason. The screen never shows the roll number.
        var sheet = await OkJsonAsync(examAdmin.GetAsync($"/api/workflow/submissions/{id}/marking"));
        Assert.DoesNotContain(roll, sheet.GetRawText());
        var questions = sheet.GetProperty("questions").EnumerateArray().ToList();
        var first = questions[0];
        Assert.Equal(1m, first.GetProperty("ai").GetProperty("marks").GetDecimal());
        Assert.Contains("without an approved answer key", first.GetProperty("ai").GetProperty("reviewReason").GetString());
        Assert.All(questions.Skip(1), q => Assert.False(q.GetProperty("ai").GetProperty("answered").GetBoolean()));
        var firstId = first.GetProperty("questionId").GetInt32();
        Assert.Equal(BadRequest, (await examAdmin.PutAsync($"/api/workflow/submissions/{id}/marks",
            new { marks = new[] { new { questionId = firstId, marks = 0.5m, reason = (string?)null } }, rowVersion = RowVersion(sheet) })).StatusCode);
        sheet = await OkJsonAsync(examAdmin.PutAsync($"/api/workflow/submissions/{id}/marks",
            new { marks = new[] { new { questionId = firstId, marks = 0.5m, reason = (string?)"The example is wrong." } }, rowVersion = RowVersion(sheet) }));
        await RefusedAsync(examAdmin.PostAsync($"/api/workflow/submissions/{id}/submit", new { rowVersion = RowVersion(sheet) }), UnprocessableEntity, "Check every question");
        sheet = await OkJsonAsync(examAdmin.PutAsync($"/api/workflow/submissions/{id}/marks", new
        {
            marks = questions.Skip(1).Select(q => new { questionId = q.GetProperty("questionId").GetInt32(), marks = 0m, reason = (string?)null }), rowVersion = RowVersion(sheet)
        }));
        sheet = await OkJsonAsync(examAdmin.PostAsync($"/api/workflow/submissions/{id}/submit", new { rowVersion = RowVersion(sheet) }));
        Assert.Equal("awaitingApproval", Status(sheet));

        // Only a Super Admin who did not work on it approves; the marks are then final and locked.
        Assert.Equal(Forbidden, (await examAdmin.PostAsync($"/api/workflow/submissions/{id}/approve", new { rowVersion = RowVersion(sheet) })).StatusCode);
        var queue = await OkJsonAsync(Api.Admin.GetAsync("/api/workflow/approvals?search=" + number));
        Assert.DoesNotContain(roll, queue.GetRawText());
        var approved = await OkJsonAsync(Api.Admin.PostAsync($"/api/workflow/submissions/{id}/approve", new { rowVersion = RowVersion(sheet) }));
        Assert.Equal(("approved", 0.5m), (Status(approved), approved.GetProperty("finalMarks").GetDecimal()));
        await RefusedAsync(examAdmin.PutAsync($"/api/workflow/submissions/{id}/marks",
            new { marks = new[] { new { questionId = firstId, marks = 3m, reason = (string?)"x" } }, rowVersion = RowVersion(approved) }), UnprocessableEntity, "approved and final");

        foreach (var sql in new[]
        {
            $"UPDATE SubmissionCheckedMarks SET Marks = 5 WHERE SubmissionId = {id}", $"UPDATE SubmissionAiMarks SET Marks = 0 WHERE SubmissionId = {id}",
            $"UPDATE StudentAnswerSubmissions SET FinalMarks = 50 WHERE Id = {id}", $"DELETE FROM SubmissionPages WHERE SubmissionId = {id}",
            $"UPDATE CheckingQuestions SET Marks = 1 WHERE CheckingQuestionPaperId = {paper.GetProperty("id").GetInt32()}"
        })
            Assert.ThrowsAny<Exception>(() => Api.QueryAsync(db => db.Database.ExecuteSqlRawAsync(sql)).GetAwaiter().GetResult());
        var actions = await Api.QueryAsync(db => db.AuditLogs.Where(a => a.EntityType == "StudentAnswerSubmission" && a.EntityId == id.ToString()).Select(a => a.Action).ToListAsync());
        foreach (var action in new[] { AuditActions.CheckingStarted, AuditActions.CheckingPagesAdded, AuditActions.CheckingSent, AuditActions.CheckingEvaluated,
            AuditActions.CheckingMarksChecked, AuditActions.CheckingSubmitted, AuditActions.CheckingApproved }) Assert.Contains(action, actions);
    }

    [Fact]
    public async Task Without_an_AI_key_a_sent_answer_book_waits_as_ready_for_AI_checking()
    {
        const string subject = "CHK-203";
        await ReadyPaperAsync(Api.Admin, subject);
        var examAdmin = await Api.CreateNewExamAdminAsync("chk.nokey");
        var book = await StartAsync(examAdmin, "550000203", "590023", subject);
        var id = book.GetProperty("id").GetInt32();
        book = await OkJsonAsync(PostPages(examAdmin, id, (InsidePages("590023", 1), "page.pdf")));
        Api.Evaluator.IsConfigured = false;
        try
        {
            // The missing key does not stop the book being sent: it waits in the list, and nothing takes it.
            Assert.True(book.GetProperty("canSend").GetBoolean());
            book = await OkJsonAsync(examAdmin.PostAsync($"/api/workflow/submissions/{id}/send", new { rowVersion = RowVersion(book) }));
            Assert.Equal("queued", Status(book));
            Assert.False(book.GetProperty("aiConfigured").GetBoolean());
            Assert.False(book.GetProperty("canSend").GetBoolean());
            Assert.True(book.GetProperty("canEdit").GetBoolean());
            var ready = await OkJsonAsync(examAdmin.GetAsync("/api/workflow/submissions?status=queued&pageSize=100"));
            Assert.Contains(ready.GetProperty("items").EnumerateArray(), s => s.GetProperty("id").GetInt32() == id);
            await Task.Delay(1500);
            book = await OkJsonAsync(examAdmin.GetAsync($"/api/workflow/submissions/{id}"));
            Assert.Equal("queued", Status(book));

            // Changing its pages takes it out of the list until it is sent again.
            book = await OkJsonAsync(PostPages(examAdmin, id, (InsidePages("590023", 2), "more.pdf")));
            Assert.Equal("draft", Status(book));
            book = await OkJsonAsync(examAdmin.PostAsync($"/api/workflow/submissions/{id}/send", new { rowVersion = RowVersion(book) }));
            Assert.Equal("queued", Status(book));
        }
        finally
        {
            Api.Evaluator.IsConfigured = true;
        }

        // Once the key is there, the waiting book is checked by itself.
        AnswerFirstQuestion($"{subject} Checking Test", 3);
        book = await WaitForAsync(examAdmin, $"/api/workflow/submissions/{id}", "queued", "evaluating");
        Assert.Equal("marked", Status(book));
    }

    [Fact]
    public async Task The_paper_of_a_subject_is_reused_and_nobody_approves_an_answer_book_they_worked_on()
    {
        var superAdmin = await Api.CreateApproverAsync("chk.super");
        const string subject = "CHK-202";
        await ReadyPaperAsync(Api.Admin, subject);

        // A second candidate of the same subject finds the paper ready at once.
        var book = await StartAsync(superAdmin, "550000202", "590022", subject);
        Assert.Equal("ready", book.GetProperty("questionPaper").GetProperty("status").GetString());
        var id = book.GetProperty("id").GetInt32();
        book = await OkJsonAsync(PostPages(superAdmin, id, (InsidePages("590022", 1), "page.pdf")));
        AnswerFirstQuestion($"{subject} Checking Test", 4);
        await OkJsonAsync(superAdmin.PostAsync($"/api/workflow/submissions/{id}/send", new { rowVersion = RowVersion(book) }));
        book = await WaitForAsync(superAdmin, $"/api/workflow/submissions/{id}", "queued", "evaluating");
        Assert.Equal("marked", Status(book));

        var sheet = await OkJsonAsync(superAdmin.GetAsync($"/api/workflow/submissions/{id}/marking"));
        sheet = await OkJsonAsync(superAdmin.PutAsync($"/api/workflow/submissions/{id}/marks", new
        {
            marks = sheet.GetProperty("questions").EnumerateArray().Select(q => new { questionId = q.GetProperty("questionId").GetInt32(), marks = q.GetProperty("ai").GetProperty("marks").GetDecimal(), reason = (string?)null }),
            rowVersion = RowVersion(sheet)
        }));
        sheet = await OkJsonAsync(superAdmin.PostAsync($"/api/workflow/submissions/{id}/submit", new { rowVersion = RowVersion(sheet) }));
        Assert.Contains("another Super Admin", sheet.GetProperty("approvalBlocker").GetString());
        await RefusedAsync(superAdmin.PostAsync($"/api/workflow/submissions/{id}/approve", new { rowVersion = RowVersion(sheet) }), UnprocessableEntity, "another Super Admin");

        // The other Super Admin confirmed the paper, so they may not decide either; a third one sends it back for correction.
        await RefusedAsync(Api.Admin.PostAsync($"/api/workflow/submissions/{id}/send-back", new { forReevaluation = false, reason = "Check Q1.", rowVersion = RowVersion(sheet) }),
            UnprocessableEntity, "another Super Admin");
        var third = await Api.CreateApproverAsync("chk.third");
        var back = await OkJsonAsync(third.PostAsync($"/api/workflow/submissions/{id}/send-back", new { forReevaluation = false, reason = "Check Q1.", rowVersion = RowVersion(sheet) }));
        Assert.Equal("marked", Status(back));
        Assert.Equal("sentBackForCorrection", back.GetProperty("decisions")[0].GetProperty("decision").GetString());
    }
}
