using System.Net;
using System.Text.Json;
using GradeX.Application.Common;
using GradeX.Domain.Academics;
using GradeX.Domain.Evaluation;
using GradeX.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using static System.Net.HttpStatusCode;

namespace GradeX.IntegrationTests;

/// <summary>Phase 4: page barcodes, AI evaluation, the automated checks, Physical Examination Control and the report.</summary>
public partial class ScanningTests
{
    /// <summary>Part I: attempt any 2 of 3, two marks each. Part II: one question of six marks. Ten marks in all, four to pass.</summary>
    private async Task AddQuestionsAsync(Setup setup, string title) => await Api.QueryAsync(async db =>
    {
        var version = await db.PaperVersions.Include(v => v.Paper).SingleAsync(v => v.PaperId == setup.PaperId);
        (version.TotalMarks, version.Paper.Title) = (10, title);
        var subject = await db.ExaminationSubjects.SingleAsync(s => s.ExaminationId == setup.ExaminationId);
        (subject.MaximumMarks, subject.PassingMarks) = (10, 4);
        var key = await db.AnswerKeys.SingleAsync(k => k.PaperVersionId == version.Id);
        var rubric = await db.MarkingRubrics.SingleAsync(r => r.PaperVersionId == version.Id);
        var first = new PaperPart { PaperVersionId = version.Id, SortOrder = 1, Title = "Part I", MaximumMarks = 4, AttemptCount = 2 };
        var second = new PaperPart { PaperVersionId = version.Id, SortOrder = 2, Title = "Part II", MaximumMarks = 6 };
        foreach (var (part, number, text, marks) in new[]
        {
            (first, "1", "Define a quadratic equation.", 2m), (first, "2", "State the general term of an A.P.", 2m), (first, "3", "State the binomial theorem.", 2m), (second, "4", "Solve x2 - 7x + 12 = 0.", 6m)
        })
        {
            var question = new Question { Part = part, SortOrder = int.Parse(number), Number = number, Text = text, AnswerType = AnswerType.Short, MaximumMarks = marks };
            key.Items.Add(new AnswerKeyItem { Question = question, ModelAnswer = $"Model answer {number}" });
            rubric.Items.Add(new RubricItem
            {
                Question = question, Points = [new RubricPoint { SortOrder = 1, Description = "Method", Marks = marks / 2, AllowsPartial = true }, new RubricPoint { SortOrder = 2, Description = "Result", Marks = marks / 2 }]
            });
        }
        return await db.SaveChangesAsync();
    });

    private static (ReadResult Read, MarkResult Mark) Reply(string reference, int page, decimal method, decimal result, double confidence = 0.95) =>
        (new(reference, [page], $"Answer to {reference}", confidence, 0.95, null), new(reference, [new(1, method, "Method"), new(2, result, "Result")], 0.95, "Reasoning", "Feedback for the student", null));

    /// <summary>What the stand-in for the AI reads in books of this paper, and how it marks each answer it is sent.</summary>
    private void Answers(string title, (ReadResult Read, MarkResult Mark)[] replies, params ReadResult[] stray)
    {
        Api.Evaluator.Readings[title] = _ => new ReadingResult("Test evaluator", [.. replies.Select(r => r.Read), .. stray], 1000, 100);
        Api.Evaluator.Markings[title] = m => new MarkingResult("Test evaluator", [.. replies.Where(r => m.Answers.Any(a => a.Ref == r.Mark.Ref)).Select(r => r.Mark)], 1000, 100);
    }

    private static async Task<JsonElement> WaitEvaluatedAsync(ApiUser user, int bookId)
    {
        for (var i = 0; i < 300; i++)
        {
            var report = await OkJsonAsync(user.GetAsync($"/api/evaluations/{bookId}/report"));
            if (report.GetProperty("stage").GetString() is not ("reading" or "aiMarking")) return report;
            await Task.Delay(200);
        }
        throw new TimeoutException("The answer book was not evaluated in time.");
    }

    [Fact]
    public async Task Ai_recommends_without_seeing_who_the_student_is_and_physical_control_decides()
    {
        const string title = "Evaluation test paper";
        var setup = await SeedAsync("52");
        await AddQuestionsAsync(setup, title);
        await AddSerialsAsync(Admin, setup, 2);
        Answers(title, [Reply("Q1", 2, 1, 1), Reply("Q2", 2, 0.5m, 0), Reply("Q3", 3, 1, 1, confidence: 0.5), Reply("Q4", 4, 2, 9)], new ReadResult(null, [5], "rough work", 1, 0, "Sums"));

        // Scan a booklet with its serial and page number printed on every page, confirm the cover and approve it.
        var operator_ = await Api.CreateStaffAsync("eval.operator");
        var batchId = await OpenBatchAsync(operator_, setup);
        var serial = $"{setup.Prefix}0001";
        var pdf = AnswerBookScan.Pdf(Book(setup, serial) with { PageBarcode = n => $"{serial}-{n + 1:00}" });
        var id = (await UploadAsync(operator_, batchId, ("book.pdf", pdf))).GetProperty("files")[0].GetProperty("answerBookId").GetInt32();
        var book = await WaitProcessedAsync(operator_, id);
        await ConfirmCoverAsync(operator_, id, book, setup);
        var pages = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{id}/pages"));
        Assert.Equal("complete", pages.GetProperty("status").GetString());
        Assert.All(pages.GetProperty("pages").EnumerateArray().Skip(1), p => Assert.Equal("matched", p.GetProperty("barcodeStatus").GetString()));
        Assert.Equal(2, pages.GetProperty("pages")[1].GetProperty("barcodePageNumber").GetInt32());
        book = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{id}"));
        Assert.True("verified" == book.GetProperty("status").GetString(), book.GetRawText() + (await OkJsonAsync(operator_.GetAsync($"/api/answer-book-exceptions?answerBookId={id}"))).GetRawText());
        await OkJsonAsync(Admin.PostAsync($"/api/answer-books/{id}/approve", new { rowVersion = book.GetProperty("rowVersion").GetString() }));

        // Hand-over starts the reading by itself. It holds no identity and no answer key.
        var report = await WaitEvaluatedAsync(Admin, id);
        Assert.Equal(("mappingReview", 2), (report.GetProperty("stage").GetString(), report.GetProperty("answersToCheck").GetInt32()));
        var readRequest = Assert.Single(Api.Evaluator.ReadingRequests, r => r.Subject == title);
        Assert.Equal([2, 3, 4, 5], readRequest.Pages.Select(p => p.Number));
        var sent = JsonSerializer.Serialize(readRequest with { Pages = [] });
        foreach (var secret in new[] { serial, "241056", "Candidate", "REG-52", "Model answer" }) Assert.DoesNotContain(secret, sent);
        Assert.DoesNotContain(Api.Evaluator.MarkingRequests, r => r.Subject == title);

        // The answers the AI was sure of are confirmed; the hard-to-read one and the stray writing wait for a person.
        var reading = await OkJsonAsync(Admin.GetAsync($"/api/evaluations/{id}/reading"));
        var read = reading.GetProperty("answers").EnumerateArray().ToList();
        Assert.Equal(["confirmed", "confirmed", "needsReview", "confirmed", "needsReview"], read.Select(a => a.GetProperty("status").GetString()));
        Assert.Contains("hard to read", read[2].GetProperty("doubts")[0].GetString());
        Assert.Contains("could not tie", read[4].GetProperty("doubts")[0].GetString());
        Assert.True(reading.GetProperty("canReview").GetBoolean());
        foreach (var secret in new[] { serial, "241056", "Candidate", "REG-52" }) Assert.DoesNotContain(secret, reading.GetRawText());
        var third = reading.GetProperty("questions")[2].GetProperty("id").GetInt32();
        string Review(int index) => $"/api/evaluations/{id}/reading/answers/{read[index].GetProperty("id").GetInt32()}";

        // Nothing is marked while a decision is open.
        await RefusedAsync(Admin.PostAsync($"/api/evaluations/{id}/reading/send"), UnprocessableEntity, "2 pieces of writing still need a decision");
        await RefusedAsync(Admin.PutAsync(Review(2), new { status = "confirmed" }), BadRequest, "Choose the question");
        await RefusedAsync(Admin.PutAsync(Review(2), new { status = "confirmed", questionId = reading.GetProperty("questions")[0].GetProperty("id").GetInt32() + 1000 }), UnprocessableEntity, "question of this paper");
        await OkJsonAsync(Admin.PutAsync(Review(2), new { status = "confirmed", questionId = third, transcript = "The binomial theorem, as read by a person.", reason = "Checked against page 3." }));
        await OkJsonAsync(Admin.PutAsync(Review(4), new { status = "notAnAnswer" }));
        await OkJsonAsync(Admin.PostAsync($"/api/evaluations/{id}/reading/send"));
        report = await WaitEvaluatedAsync(Admin, id);
        Assert.Equal("awaitingApproval", report.GetProperty("stage").GetString());
        Assert.Equal(0, report.GetProperty("problems").GetArrayLength());

        // Marking gets the confirmed answers with the pages they are on, the answer key and rubric, and still no identity.
        var markRequest = Assert.Single(Api.Evaluator.MarkingRequests, r => r.Subject == title);
        Assert.Equal([2, 3, 4], markRequest.Pages.Select(p => p.Number));
        Assert.Equal("The binomial theorem, as read by a person.", markRequest.Answers.Single(a => a.Ref == "Q3").Transcript);
        sent = JsonSerializer.Serialize(markRequest with { Pages = [] });
        foreach (var secret in new[] { serial, "241056", "Candidate", "REG-52", "rough work" }) Assert.DoesNotContain(secret, sent);
        Assert.Contains("Model answer 4", sent);

        // What the AI read is kept as it was, beside every change made to it.
        reading = await OkJsonAsync(Admin.GetAsync($"/api/evaluations/{id}/reading"));
        Assert.False(reading.GetProperty("canReview").GetBoolean());
        Assert.Equal("Answer to Q3", reading.GetProperty("answers")[2].GetProperty("transcript").GetString());
        Assert.Equal(2, reading.GetProperty("history").GetArrayLength());
        await RefusedAsync(Admin.PutAsync(Review(4), new { status = "needsReview" }), UnprocessableEntity, "sent for marking");
        Assert.Contains("cannot be changed", (await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db => db.Database.ExecuteSqlRawAsync("UPDATE ReadAnswers SET Transcript = N'x'")))).Message);
        Assert.Contains("cannot be changed or deleted", (await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db => db.Database.ExecuteSqlRawAsync("DELETE ReadAnswerChanges")))).Message);

        // All-or-none marks beyond the criterion are cut to what it carries; the best two of Part I count: 2 + 2 + (2 + 3).
        Assert.Equal(9, report.GetProperty("recommendedTotal").GetDecimal());
        Assert.Equal(JsonValueKind.Null, report.GetProperty("totalMarks").ValueKind);
        Assert.Equal("241056", report.GetProperty("rollNumber").GetString());
        Assert.Equal("rough work", report.GetProperty("unmatched")[0].GetProperty("transcript").GetString());

        // Physical Examination Control: an Exam Admin checks the marks, seeing the book by its code only; a Super Admin
        // who gave none of them approves. A student never sees the list.
        var control = await Api.CreateStaffAsync("eval.control");
        var approver = await Api.CreateApproverAsync("eval.approver");
        var student = await Api.CreateReadyUserAsync("eval.student", Student);
        Assert.Equal(Forbidden, (await student.GetAsync("/api/marking")).StatusCode);
        var code = report.GetProperty("code").GetString();
        var listed = (await OkJsonAsync(control.GetAsync($"/api/marking?filter=toCheck&search={code}"))).GetProperty("items")[0];
        Assert.Equal((4, 0, "awaitingApproval", true), (listed.GetProperty("questions").GetInt32(), listed.GetProperty("marked").GetInt32(),
            listed.GetProperty("stage").GetString(), listed.GetProperty("canReview").GetBoolean()));
        Assert.False(listed.GetProperty("canApprove").GetBoolean());

        // Whoever worked on the book may check it but never approve it: here the Super Admin checked its answers and sent it for marking.
        var own = await OkJsonAsync(Admin.GetAsync($"/api/marking/{id}"));
        Assert.True(own.GetProperty("canMark").GetBoolean());
        Assert.False(own.GetProperty("canApprove").GetBoolean());
        Assert.Contains("another Super Admin must approve", own.GetProperty("approvalBlocker").GetString());
        await RefusedAsync(Admin.PostAsync($"/api/marking/{id}/approve", new { }), UnprocessableEntity, "another Super Admin must approve");
        Assert.True((await OkJsonAsync(approver.GetAsync($"/api/marking/{id}"))).GetProperty("canApprove").GetBoolean());

        var marking = await OkJsonAsync(control.GetAsync($"/api/marking/{id}"));
        Assert.True(marking.GetProperty("canMark").GetBoolean());
        Assert.Contains("A Super Admin approves", marking.GetProperty("approvalBlocker").GetString());
        foreach (var secret in new[] { serial, "241056", "Candidate 2", "REG-52" }) Assert.DoesNotContain(secret, marking.GetRawText());
        var questions = marking.GetProperty("questions").EnumerateArray().ToList();
        Assert.Equal("Attempt any 2 out of 3", questions[0].GetProperty("attemptRule").GetString());
        // Checked by a person, the hard-to-read answer no longer carries the AI's doubt about the writing.
        Assert.False(questions[2].GetProperty("recommendation").GetProperty("needsReview").GetBoolean());
        Assert.Equal("The binomial theorem, as read by a person.", questions[2].GetProperty("recommendation").GetProperty("transcript").GetString());
        Assert.Contains("rubric does not allow", questions[3].GetProperty("recommendation").GetProperty("reviewReason").GetString());

        // Pages reach the reviewer without their barcode, and of the cover only the writing lines.
        var page = await control.GetAsync($"/api/marking/{id}/pages/2");
        Assert.Equal("image/jpeg", page.Content.Headers.ContentType?.MediaType);
        using (var cover = SKBitmap.Decode(await (await control.GetAsync($"/api/marking/{id}/pages/1")).Content.ReadAsByteArrayAsync())) Assert.True(cover.Width > cover.Height);

        // Each question is confirmed or changed on its own; a different mark needs a reason.
        Task<HttpResponseMessage> Mark(int index, decimal marks, string? reason = null, int? recommendation = null) =>
            control.PutAsync($"/api/marking/{id}/questions/{questions[index].GetProperty("id").GetInt32()}", new
            {
                marks, reason, feedback = "Revise this topic.", recommendationId = recommendation ?? questions[index].GetProperty("recommendation").GetProperty("id").GetInt32()
            });
        await OkJsonAsync(Mark(0, 2));
        await RefusedAsync(Mark(1, 1), UnprocessableEntity, "Say why");
        await RefusedAsync(Mark(1, 3, "Generous."), UnprocessableEntity, "at most");
        await RefusedAsync(Mark(1, 0.5m, recommendation: 1_000_000), Conflict, "changed");
        await RefusedAsync(Mark(1, 0.555m, "Precise."), BadRequest, "two decimal places");
        await OkJsonAsync(Mark(1, 1, "The formula is right; only the sign of d is missing."));
        Assert.Equal("underReview", (await OkJsonAsync(Admin.GetAsync($"/api/evaluations/{id}/report"))).GetProperty("stage").GetString());
        await RefusedAsync(approver.PostAsync($"/api/marking/{id}/approve", new { }), UnprocessableEntity, "2 questions have no mark yet: 3, 4");
        await RefusedAsync(Admin.PostAsync($"/api/evaluations/{id}/run"), UnprocessableEntity, "started checking");
        await OkJsonAsync(Mark(2, 0, "This is the definition of a series, not the theorem."));
        // A Super Admin who gives a mark may no longer approve: another one must.
        var marker = await Api.CreateApproverAsync("eval.marker");
        await OkJsonAsync(marker.PutAsync($"/api/marking/{id}/questions/{questions[3].GetProperty("id").GetInt32()}",
            new { marks = 5, recommendationId = questions[3].GetProperty("recommendation").GetProperty("id").GetInt32() }));
        await RefusedAsync(marker.PostAsync($"/api/marking/{id}/approve", new { }), UnprocessableEntity, "checked or changed marks");
        // The Exam Admin who checked can never approve, by permission.
        Assert.Equal(Forbidden, (await control.PostAsync($"/api/marking/{id}/approve", new { })).StatusCode);
        Assert.Equal(Forbidden, (await control.PostAsync($"/api/marking/{id}/reject", new { reason = "No." })).StatusCode);
        Assert.Equal(8, (await OkJsonAsync(approver.PostAsync($"/api/marking/{id}/approve", new { comment = "Clear work." }))).GetProperty("totalMarks").GetDecimal());

        // Approved marks are final, by the API and by the database; the AI's recommendations stay as they were.
        await RefusedAsync(Mark(0, 2), UnprocessableEntity, "approved and final");
        await RefusedAsync(approver.PostAsync($"/api/marking/{id}/reject", new { reason = "Too late." }), UnprocessableEntity, "approved and final");
        // Only this book's rows: other tests' approved sheets are also held by compiled results.
        foreach (var sql in new[] { $"UPDATE ExaminerMarks SET Marks = 0 WHERE MarkSheetId IN (SELECT Id FROM MarkSheets WHERE AnswerBookId = {id})",
            $"UPDATE MarkSheets SET TotalMarks = 10 WHERE AnswerBookId = {id}", $"DELETE MarkSheets WHERE AnswerBookId = {id} AND Status = 'Submitted'" })
            Assert.Contains("cannot be changed", (await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db => db.Database.ExecuteSqlRawAsync(sql)))).Message);
        Assert.Contains("cannot be changed or deleted", (await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db => db.Database.ExecuteSqlRawAsync("UPDATE MarkRecommendations SET RecommendedMarks = 0")))).Message);

        // The report keeps both: 2 and 1 of Part I count, question 3 does not.
        report = await OkJsonAsync(Admin.GetAsync($"/api/evaluations/{id}/report"));
        Assert.Equal("approved", report.GetProperty("stage").GetString());
        Assert.Equal((9m, 8m, true), (report.GetProperty("recommendedTotal").GetDecimal(), report.GetProperty("totalMarks").GetDecimal(), report.GetProperty("passed").GetBoolean()));
        Assert.Equal([3m, 5m], report.GetProperty("parts").EnumerateArray().Select(p => p.GetProperty("marks").GetDecimal()));
        Assert.Equal([true, true, false], report.GetProperty("parts")[0].GetProperty("questions").EnumerateArray().Select(q => q.GetProperty("mark").GetProperty("counts").GetBoolean()));
        Assert.Equal(("Test eval.control", "Test eval.approver"), (report.GetProperty("reviewer").GetString(), report.GetProperty("approvedBy").GetString()));
        var markedBy = await Api.QueryAsync(db => db.MarkSheets.Where(s => s.AnswerBookId == id).SelectMany(s => s.Marks).Where(m => m.MarkedBy != null).Select(m => m.MarkedBy!.Value).Distinct().CountAsync());
        Assert.Equal(2, markedBy);

        var row = (await OkJsonAsync(control.GetAsync($"/api/evaluations?stage=approved&examinationId={setup.ExaminationId}"))).GetProperty("items")[0];
        Assert.Equal(8m, row.GetProperty("totalMarks").GetDecimal());
    }

    [Fact]
    public async Task A_failed_evaluation_is_repeated_checked_and_a_rejected_book_comes_back()
    {
        const string title = "Failing test paper";
        var setup = await SeedAsync("62");
        await AddQuestionsAsync(setup, title);
        await AddSerialsAsync(Admin, setup, 2);
        Api.Evaluator.Readings[title] = _ => throw new BusinessRuleException("The AI service refused the request.");
        var operator_ = await Api.CreateStaffAsync("eval.operator2");
        var batchId = await OpenBatchAsync(operator_, setup);
        var id = (await UploadAsync(operator_, batchId, ("book.pdf", AnswerBookScan.Pdf(Book(setup, $"{setup.Prefix}0001"))))).GetProperty("files")[0].GetProperty("answerBookId").GetInt32();
        await ConfirmCoverAsync(operator_, id, await WaitProcessedAsync(operator_, id), setup);
        await OkJsonAsync(Admin.PostAsync($"/api/answer-books/{id}/approve", new { rowVersion = (await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{id}"))).GetProperty("rowVersion").GetString() }));

        var report = await WaitEvaluatedAsync(Admin, id);
        Assert.Equal(("failed", "The AI service refused the request."), (report.GetProperty("stage").GetString(), report.GetProperty("error").GetString()));
        var control = await Api.CreateStaffAsync("eval.control2");
        var ai = await Api.CreateStaffAsync("eval.ai");
        Assert.Contains("evaluation failed", (await OkJsonAsync(control.GetAsync($"/api/marking/{id}"))).GetProperty("blocker").GetString());

        // Asked again, it reads; one piece cannot be read, so the automated checks stop the book until someone accepts that.
        Answers(title, [Reply("Q1", 2, 1, 1), Reply("Q2", 3, 1, 1, confidence: 0.4)]);
        await OkJsonAsync(ai.PostAsync($"/api/evaluations/{id}/run"));
        Assert.Equal("mappingReview", (await WaitEvaluatedAsync(ai, id)).GetProperty("stage").GetString());
        var unsure = (await OkJsonAsync(ai.GetAsync($"/api/evaluations/{id}/reading"))).GetProperty("answers")[1].GetProperty("id").GetInt32();
        await OkJsonAsync(ai.PutAsync($"/api/evaluations/{id}/reading/answers/{unsure}", new { status = "unreadable", reason = "Ink has run." }));
        await OkJsonAsync(ai.PostAsync($"/api/evaluations/{id}/reading/send"));
        report = await WaitEvaluatedAsync(ai, id);
        Assert.Equal("needsCorrection", report.GetProperty("stage").GetString());
        Assert.Contains("page 3 could not be read", Assert.Single(report.GetProperty("problems").EnumerateArray()).GetString());
        Assert.Equal(1, (await OkJsonAsync(ai.GetAsync($"/api/evaluations?stage=needsCorrection&examinationId={setup.ExaminationId}"))).GetProperty("items")[0].GetProperty("problems").GetInt32());
        Assert.Contains("automated checks", (await OkJsonAsync(control.GetAsync($"/api/marking/{id}"))).GetProperty("blocker").GetString());
        await RefusedAsync(ai.PostAsync($"/api/evaluations/{id}/accept-checks", new { reason = " " }), BadRequest, "Say why");
        await OkJsonAsync(ai.PostAsync($"/api/evaluations/{id}/accept-checks", new { reason = "The reviewer reads page 3 from the scan." }));
        report = await OkJsonAsync(Admin.GetAsync($"/api/evaluations/{id}/report"));
        Assert.Equal(("awaitingApproval", "Test eval.ai"), (report.GetProperty("stage").GetString(), report.GetProperty("checksAcceptedBy").GetString()));
        await RefusedAsync(ai.PostAsync($"/api/evaluations/{id}/accept-checks", new { reason = "Again." }), UnprocessableEntity, "Only a book");

        // An Exam Admin checks a mark; a Super Admin rejects the book with a reason; it is kept, and the book goes back.
        var approver = await Api.CreateApproverAsync("eval.approver2");
        var marking = await OkJsonAsync(control.GetAsync($"/api/marking/{id}"));
        Assert.Equal("The reviewer reads page 3 from the scan.", marking.GetProperty("checksNote").GetString());
        var first = marking.GetProperty("questions")[0];
        await OkJsonAsync(control.PutAsync($"/api/marking/{id}/questions/{first.GetProperty("id").GetInt32()}", new { marks = 2, recommendationId = first.GetProperty("recommendation").GetProperty("id").GetInt32() }));
        await RefusedAsync(approver.PostAsync($"/api/marking/{id}/reject", new { reason = "" }), BadRequest, "Say why");
        await OkJsonAsync(approver.PostAsync($"/api/marking/{id}/reject", new { reason = "Page 3 must be scanned again and read." }));
        report = await OkJsonAsync(Admin.GetAsync($"/api/evaluations/{id}/report"));
        Assert.Equal("returned", report.GetProperty("stage").GetString());
        Assert.Equal(("Test eval.approver2", "Page 3 must be scanned again and read."),
            (report.GetProperty("lastRejection").GetProperty("reviewer").GetString(), report.GetProperty("lastRejection").GetProperty("reason").GetString()));
        Assert.Equal(JsonValueKind.Null, report.GetProperty("totalMarks").ValueKind);
        Assert.Contains("sent back", (await OkJsonAsync(control.GetAsync($"/api/marking/{id}"))).GetProperty("blocker").GetString());
        Assert.Contains("cannot be changed", (await Assert.ThrowsAnyAsync<Exception>(() =>
            Api.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE MarkSheets SET Comment = N'x' WHERE AnswerBookId = {id}")))).Message);

        // Evaluated again, it leaves the returned list; the rejection stays on the report.
        Answers(title, [Reply("Q1", 2, 1, 1), Reply("Q2", 3, 1, 1)]);
        await OkJsonAsync(ai.PostAsync($"/api/evaluations/{id}/run"));
        report = await WaitEvaluatedAsync(ai, id);
        Assert.Equal("awaitingApproval", report.GetProperty("stage").GetString());
        Assert.Equal("Page 3 must be scanned again and read.", report.GetProperty("lastRejection").GetProperty("reason").GetString());
        Assert.Equal(0, (await OkJsonAsync(control.GetAsync($"/api/marking?filter=returned&search={report.GetProperty("code").GetString()}"))).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Only_super_admin_sets_when_ai_results_go_to_a_person()
    {
        var examAdmin = await Api.CreateStaffAsync("eval.settings");
        var settings = await OkJsonAsync(examAdmin.GetAsync("/api/evaluations/settings"));
        Assert.Equal((0.85m, true), (settings.GetProperty("reliableConfidence").GetDecimal(), settings.GetProperty("autoConfirmMappings").GetBoolean()));
        Assert.Equal(Forbidden, (await examAdmin.PutAsync("/api/evaluations/settings", new { reliableConfidence = 0.5, autoConfirmMappings = false })).StatusCode);
        await RefusedAsync(Admin.PutAsync("/api/evaluations/settings", new { reliableConfidence = 0.3, autoConfirmMappings = true }), BadRequest, "between 50% and 99%");
        try
        {
            await OkJsonAsync(Admin.PutAsync("/api/evaluations/settings", new { reliableConfidence = 0.9, autoConfirmMappings = false }));
            settings = await OkJsonAsync(examAdmin.GetAsync("/api/evaluations/settings"));
            Assert.Equal((0.9m, false), (settings.GetProperty("reliableConfidence").GetDecimal(), settings.GetProperty("autoConfirmMappings").GetBoolean()));
            Assert.Equal(0.9m, (await OkJsonAsync(examAdmin.GetAsync("/api/evaluations/service"))).GetProperty("reliableConfidence").GetDecimal());
            Assert.Contains("CK_EvaluationSettings_Single", (await Assert.ThrowsAnyAsync<Exception>(() =>
                Api.QueryAsync(db => db.Database.ExecuteSqlRawAsync("INSERT EvaluationSettings (Id, ReliableConfidence, AutoConfirmMappings) VALUES (2, 0.8, 1)")))).Message);
        }
        finally
        {
            await OkJsonAsync(Admin.PutAsync("/api/evaluations/settings", new { reliableConfidence = 0.85, autoConfirmMappings = true }));
        }
    }

    [Fact]
    public async Task A_busy_service_is_tried_again_by_itself()
    {
        const string title = "Busy test paper";
        var setup = await SeedAsync("64");
        await AddQuestionsAsync(setup, title);
        await AddSerialsAsync(Admin, setup, 2);
        var calls = 0;
        Answers(title, [Reply("Q1", 2, 1, 1)]);
        var works = Api.Evaluator.Readings[title];
        Api.Evaluator.Readings[title] = r => Interlocked.Increment(ref calls) == 1 ? throw new ServiceBusyException("The AI service is busy.") : works(r);
        var operator_ = await Api.CreateStaffAsync("eval.busy");
        var batchId = await OpenBatchAsync(operator_, setup);
        var id = (await UploadAsync(operator_, batchId, ("book.pdf", AnswerBookScan.Pdf(Book(setup, $"{setup.Prefix}0001"))))).GetProperty("files")[0].GetProperty("answerBookId").GetInt32();
        await ConfirmCoverAsync(operator_, id, await WaitProcessedAsync(operator_, id), setup);
        await OkJsonAsync(Admin.PostAsync($"/api/answer-books/{id}/approve", new { rowVersion = (await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{id}"))).GetProperty("rowVersion").GetString() }));

        // The first attempt goes back in the queue, with a time before which it is not tried again.
        AnswerReading? waiting = null;
        for (var i = 0; i < 300 && waiting is null; i++)
        {
            waiting = await Api.QueryAsync(db => db.AnswerReadings.AsNoTracking().FirstOrDefaultAsync(r => r.AnswerBookId == id && r.Attempts == 1 && r.Status == EvaluationStatus.Queued));
            if (waiting is null) await Task.Delay(200);
        }
        Assert.NotNull(waiting?.NotBefore);
        Assert.Contains("tried again by itself", waiting.Error);
        Assert.Equal("reading", (await OkJsonAsync(Admin.GetAsync($"/api/evaluations/{id}/report"))).GetProperty("stage").GetString());

        // Once that time has come, it is.
        await Api.QueryAsync(db => db.AnswerReadings.Where(r => r.Id == waiting.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.NotBefore, DateTime.UtcNow.AddHours(-1))));
        Api.Services.GetRequiredService<IEvaluationQueue>().Notify();
        var report = await WaitEvaluatedAsync(Admin, id);
        Assert.Equal(("awaitingApproval", 2m), (report.GetProperty("stage").GetString(), report.GetProperty("recommendedTotal").GetDecimal()));
        Assert.Equal(2, await Api.QueryAsync(db => db.AnswerReadings.Where(r => r.Id == waiting.Id).Select(r => r.Attempts).SingleAsync()));
    }

    [Fact]
    public async Task Pages_of_another_booklet_and_missing_pages_hold_the_book()
    {
        var setup = await SeedAsync("63");
        await AddSerialsAsync(Admin, setup, 2);
        var operator_ = await Api.CreateStaffAsync("eval.pages");
        var batchId = await OpenBatchAsync(operator_, setup);
        var serial = $"{setup.Prefix}0001";
        var pdf = AnswerBookScan.Pdf(Book(setup, serial) with { PageBarcode = n => n == 5 ? "ZZ990001-06" : $"{serial}-{n + 1:00}", RemovedPages = [3] });
        var id = (await UploadAsync(operator_, batchId, ("book.pdf", pdf))).GetProperty("files")[0].GetProperty("answerBookId").GetInt32();
        await ConfirmCoverAsync(operator_, id, await WaitProcessedAsync(operator_, id), setup);
        Assert.Equal("exception", (await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{id}"))).GetProperty("status").GetString());
        var raised = (await OkJsonAsync(operator_.GetAsync($"/api/answer-book-exceptions?answerBookId={id}"))).GetProperty("items").EnumerateArray()
            .ToDictionary(e => e.GetProperty("type").GetString()!, e => e.GetProperty("description").GetString()!);
        Assert.Contains("ZZ990001", raised["pageFromOtherBook"]);
        Assert.Contains("4", raised["incompleteBooklet"]);
    }
}
