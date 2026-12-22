using System.Net;
using System.Text.Json;
using GradeX.Application.Common;
using GradeX.Domain.Academics;
using GradeX.Domain.Evaluation;
using GradeX.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using static System.Net.HttpStatusCode;

namespace GradeX.IntegrationTests;

/// <summary>Phase 4: page barcodes, AI evaluation, the examiner's marks and the report.</summary>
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

    private static EvaluatedAnswer Reply(string reference, int page, decimal method, decimal result, double confidence = 0.95) =>
        new(reference, [page], $"Answer to {reference}", confidence, 0.95, null, [new(1, method, "Method"), new(2, result, "Result")], 0.95, "Reasoning", "Feedback for the student", null);

    private static async Task<JsonElement> WaitEvaluatedAsync(ApiUser user, int bookId)
    {
        for (var i = 0; i < 300; i++)
        {
            var report = await OkJsonAsync(user.GetAsync($"/api/evaluations/{bookId}/report"));
            if (report.GetProperty("stage").GetString() is not ("queued" or "running")) return report;
            await Task.Delay(200);
        }
        throw new TimeoutException("The answer book was not evaluated in time.");
    }

    [Fact]
    public async Task Ai_recommends_without_seeing_who_the_student_is_and_the_examiner_decides()
    {
        const string title = "Evaluation test paper";
        var setup = await SeedAsync("52");
        await AddQuestionsAsync(setup, title);
        await AddSerialsAsync(Admin, setup, 2);
        Api.Evaluator.Papers[title] = r => new EvaluationResult("Test evaluator",
            [Reply("Q1", 2, 1, 1), Reply("Q2", 2, 0.5m, 0), Reply("Q3", 3, 1, 1, confidence: 0.5), Reply("Q4", 4, 2, 9)], [new UnmatchedWriting(5, "rough work", "Sums")], 1000, 200);

        // Scan a booklet with its serial and page number printed on every page, confirm the cover and approve it.
        var operator_ = await Api.CreateReadyUserAsync("eval.operator", ScanningOperator);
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

        // Hand-over starts the evaluation by itself. What left the server holds no identity.
        var report = await WaitEvaluatedAsync(Admin, id);
        Assert.Equal("evaluated", report.GetProperty("stage").GetString());
        var request = Assert.Single(Api.Evaluator.Requests, r => r.Subject == title);
        Assert.Equal([2, 3, 4, 5], request.Pages.Select(p => p.Number));
        var sent = JsonSerializer.Serialize(request with { Pages = [] });
        foreach (var secret in new[] { serial, "241056", "Candidate", "REG-52" }) Assert.DoesNotContain(secret, sent);
        Assert.Contains("Model answer 4", sent);

        // All-or-none marks beyond the criterion are cut to what it carries; the best two of Part I count: 2 + 2 + (2 + 3).
        Assert.Equal(9, report.GetProperty("recommendedTotal").GetDecimal());
        Assert.Equal(JsonValueKind.Null, report.GetProperty("totalMarks").ValueKind);
        Assert.Equal("241056", report.GetProperty("rollNumber").GetString());
        Assert.Equal("rough work", report.GetProperty("unmatched")[0].GetProperty("transcript").GetString());

        // The examiner sees only allocated books, by code.
        var examiner = await Api.CreateReadyUserAsync("eval.examiner", Examiner);
        var stranger = await Api.CreateReadyUserAsync("eval.stranger", Examiner);
        var assignment = (await OkJsonAsync(Admin.PostAsync("/api/assignments", new { examinerId = await Api.UserIdAsync("eval.examiner"), paperId = setup.PaperId, workload = 5 }))).GetProperty("id").GetInt32();
        Assert.Equal(0, (await OkJsonAsync(examiner.GetAsync("/api/marking"))).GetProperty("totalCount").GetInt32());
        await OkJsonAsync(Admin.PostAsync($"/api/assignments/{assignment}/books"));
        var listed = (await OkJsonAsync(examiner.GetAsync("/api/marking?submitted=false"))).GetProperty("items")[0];
        Assert.Equal((4, 0, "completed"), (listed.GetProperty("questions").GetInt32(), listed.GetProperty("marked").GetInt32(), listed.GetProperty("evaluation").GetString()));
        Assert.Equal(NotFound, (await stranger.GetAsync($"/api/marking/{id}")).StatusCode);
        Assert.Equal(Forbidden, (await examiner.GetAsync($"/api/evaluations/{id}/report")).StatusCode);
        var marking = await OkJsonAsync(examiner.GetAsync($"/api/marking/{id}"));
        foreach (var secret in new[] { serial, "241056", "Candidate 2", "REG-52" }) Assert.DoesNotContain(secret, marking.GetRawText());
        var questions = marking.GetProperty("questions").EnumerateArray().ToList();
        Assert.Equal("Attempt any 2 out of 3", questions[0].GetProperty("attemptRule").GetString());
        Assert.True(questions[2].GetProperty("recommendation").GetProperty("needsReview").GetBoolean());
        Assert.Contains("rubric does not allow", questions[3].GetProperty("recommendation").GetProperty("reviewReason").GetString());

        // Pages reach the examiner without their barcode, and of the cover only the writing lines.
        var page = await examiner.GetAsync($"/api/marking/{id}/pages/2");
        Assert.Equal("image/jpeg", page.Content.Headers.ContentType?.MediaType);
        using (var cover = SKBitmap.Decode(await (await examiner.GetAsync($"/api/marking/{id}/pages/1")).Content.ReadAsByteArrayAsync())) Assert.True(cover.Width > cover.Height);

        // Each question is confirmed or changed on its own; a different mark needs a reason.
        Task<HttpResponseMessage> Mark(int index, decimal marks, string? reason = null, int? recommendation = null) =>
            examiner.PutAsync($"/api/marking/{id}/questions/{questions[index].GetProperty("id").GetInt32()}", new
            {
                marks, reason, feedback = "Revise this topic.", recommendationId = recommendation ?? questions[index].GetProperty("recommendation").GetProperty("id").GetInt32()
            });
        await OkJsonAsync(Mark(0, 2));
        await RefusedAsync(Mark(1, 1), UnprocessableEntity, "Say why");
        await RefusedAsync(Mark(1, 3, "Generous."), UnprocessableEntity, "at most");
        await RefusedAsync(Mark(1, 0.5m, recommendation: 1_000_000), Conflict, "changed");
        await RefusedAsync(Mark(1, 0.555m, "Precise."), BadRequest, "two decimal places");
        await OkJsonAsync(Mark(1, 1, "The formula is right; only the sign of d is missing."));
        await RefusedAsync(examiner.PostAsync($"/api/marking/{id}/submit"), UnprocessableEntity, "2 questions have no mark yet: 3, 4");
        await RefusedAsync(Admin.PostAsync($"/api/evaluations/{id}/run"), UnprocessableEntity, "started marking");
        await OkJsonAsync(Mark(2, 0, "This is the definition of a series, not the theorem."));
        await OkJsonAsync(Mark(3, 5));
        Assert.Equal(8, (await OkJsonAsync(examiner.PostAsync($"/api/marking/{id}/submit", new { comment = "Clear work." }))).GetProperty("totalMarks").GetDecimal());

        // Submitted marks are locked, by the API and by the database; the AI's recommendations stay as they were.
        await RefusedAsync(Mark(0, 2), UnprocessableEntity, "can no longer be changed");
        foreach (var sql in new[] { "UPDATE ExaminerMarks SET Marks = 0", "UPDATE MarkSheets SET TotalMarks = 10", "DELETE MarkSheets" })
            Assert.Contains("Submitted marks cannot be changed", (await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db => db.Database.ExecuteSqlRawAsync(sql)))).Message);
        Assert.Contains("cannot be changed or deleted", (await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db => db.Database.ExecuteSqlRawAsync("UPDATE MarkRecommendations SET RecommendedMarks = 0")))).Message);

        // The report keeps both: 2 and 1 of Part I count, question 3 does not.
        report = await OkJsonAsync(Admin.GetAsync($"/api/evaluations/{id}/report"));
        Assert.Equal((9m, 8m, true), (report.GetProperty("recommendedTotal").GetDecimal(), report.GetProperty("totalMarks").GetDecimal(), report.GetProperty("passed").GetBoolean()));
        Assert.Equal([3m, 5m], report.GetProperty("parts").EnumerateArray().Select(p => p.GetProperty("marks").GetDecimal()));
        Assert.Equal([true, true, false], report.GetProperty("parts")[0].GetProperty("questions").EnumerateArray().Select(q => q.GetProperty("mark").GetProperty("counts").GetBoolean()));
        Assert.Equal("Test eval.examiner", report.GetProperty("examiner").GetString());

        // A head examiner follows the evaluations without seeing who the candidates are.
        var head = await Api.CreateReadyUserAsync("eval.head", HeadExaminer);
        var row = (await OkJsonAsync(head.GetAsync($"/api/evaluations?stage=submitted&examinationId={setup.ExaminationId}"))).GetProperty("items")[0];
        Assert.Equal((JsonValueKind.Null, 8m), (row.GetProperty("rollNumber").ValueKind, row.GetProperty("totalMarks").GetDecimal()));
        Assert.Equal(Forbidden, (await head.PostAsync($"/api/evaluations/{id}/run")).StatusCode);

        // Cancelling the assignment does not take a submitted book away.
        await OkJsonAsync(Admin.PutAsync($"/api/assignments/{assignment}/status", new { status = "cancelled" }));
        Assert.Equal("submitted", (await OkJsonAsync(examiner.GetAsync($"/api/marking/{id}"))).GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_failed_evaluation_is_explained_can_be_repeated_and_never_stops_the_examiner()
    {
        const string title = "Failing test paper";
        var setup = await SeedAsync("62");
        await AddQuestionsAsync(setup, title);
        await AddSerialsAsync(Admin, setup, 2);
        Api.Evaluator.Papers[title] = _ => throw new BusinessRuleException("The AI service is busy.");
        var operator_ = await Api.CreateReadyUserAsync("eval.operator2", ScanningOperator);
        var batchId = await OpenBatchAsync(operator_, setup);
        var id = (await UploadAsync(operator_, batchId, ("book.pdf", AnswerBookScan.Pdf(Book(setup, $"{setup.Prefix}0001"))))).GetProperty("files")[0].GetProperty("answerBookId").GetInt32();
        await ConfirmCoverAsync(operator_, id, await WaitProcessedAsync(operator_, id), setup);
        await OkJsonAsync(Admin.PostAsync($"/api/answer-books/{id}/approve", new { rowVersion = (await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{id}"))).GetProperty("rowVersion").GetString() }));

        var report = await WaitEvaluatedAsync(Admin, id);
        Assert.Equal(("failed", "The AI service is busy."), (report.GetProperty("stage").GetString(), report.GetProperty("error").GetString()));
        var examiner = await Api.CreateReadyUserAsync("eval.byhand", Examiner);
        var assignment = (await OkJsonAsync(Admin.PostAsync("/api/assignments", new { examinerId = await Api.UserIdAsync("eval.byhand"), paperId = setup.PaperId, workload = 5 }))).GetProperty("id").GetInt32();
        await OkJsonAsync(Admin.PostAsync($"/api/assignments/{assignment}/books"));
        Assert.Contains("The AI service is busy.", (await OkJsonAsync(examiner.GetAsync($"/api/marking/{id}"))).GetProperty("notice").GetString());

        // Asked again, it works; a new answer key then makes the recommendations out of date.
        Api.Evaluator.Papers[title] = _ => new EvaluationResult("Test evaluator", [Reply("Q1", 2, 1, 1)], [], 0, 0);
        await OkJsonAsync(Admin.PostAsync($"/api/evaluations/{id}/run"));
        Assert.Equal(2, (await WaitEvaluatedAsync(Admin, id)).GetProperty("recommendedTotal").GetDecimal());
        Assert.Equal(1, (await OkJsonAsync(Admin.GetAsync($"/api/evaluations?stage=evaluated&examinationId={setup.ExaminationId}"))).GetProperty("totalCount").GetInt32());
        var service = await OkJsonAsync(Admin.GetAsync("/api/evaluations/service"));
        Assert.True(service.GetProperty("configured").GetBoolean() && service.GetProperty("evaluated").GetInt32() >= 1);
        await Api.QueryAsync(async db =>
        {
            var old = await db.AnswerKeys.Include(k => k.Items).SingleAsync(k => k.PaperVersion.PaperId == setup.PaperId);
            old.Status = DocumentStatus.Superseded;
            await db.SaveChangesAsync();
            db.AnswerKeys.Add(new AnswerKey
            {
                PaperVersionId = old.PaperVersionId, VersionNumber = 2, Status = DocumentStatus.Approved, ApprovedAt = DateTime.UtcNow, ApprovedBy = old.ApprovedBy,
                Items = [.. old.Items.Select(i => new AnswerKeyItem { QuestionId = i.QuestionId, ModelAnswer = "Corrected answer" })]
            });
            return await db.SaveChangesAsync();
        });
        var marking = await OkJsonAsync(examiner.GetAsync($"/api/marking/{id}"));
        Assert.Contains("answer key or rubric changed", marking.GetProperty("notice").GetString());

        // Marking by hand needs no recommendation and no reason.
        foreach (var question in marking.GetProperty("questions").EnumerateArray())
        {
            Assert.Equal(JsonValueKind.Null, question.GetProperty("recommendation").ValueKind);
            await OkJsonAsync(examiner.PutAsync($"/api/marking/{id}/questions/{question.GetProperty("id").GetInt32()}", new { marks = 1 }));
        }
        Assert.Equal(3, (await OkJsonAsync(examiner.PostAsync($"/api/marking/{id}/submit"))).GetProperty("totalMarks").GetDecimal());
        Assert.Equal(2, await Api.QueryAsync(db => db.EvaluationRuns.CountAsync(r => r.AnswerBookId == id && r.Status != EvaluationStatus.Queued)));
    }

    [Fact]
    public async Task Pages_of_another_booklet_and_missing_pages_hold_the_book()
    {
        var setup = await SeedAsync("63");
        await AddSerialsAsync(Admin, setup, 2);
        var operator_ = await Api.CreateReadyUserAsync("eval.pages", ScanningOperator);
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
