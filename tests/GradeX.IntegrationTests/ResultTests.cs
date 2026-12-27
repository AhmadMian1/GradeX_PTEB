using System.Text.Json;
using GradeX.Domain.Results;
using GradeX.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using static System.Net.HttpStatusCode;

namespace GradeX.IntegrationTests;

/// <summary>Phase 5, stages 5.1 to 5.3: approved subject marks become candidate results, which are validated.</summary>
public partial class ScanningTests
{
    /// <summary>Takes one candidate's answer book through scanning, AI marking, an Exam Admin's check and a Super Admin's approval.</summary>
    private async Task<int> ApprovedBookAsync(Setup setup, string title, ApiUser examAdmin, ApiUser approver)
    {
        Answers(title, [Reply("Q1", 2, 1, 1), Reply("Q2", 2, 1, 0), Reply("Q3", 3, 1, 1), Reply("Q4", 4, 2, 3)]);
        var batchId = await OpenBatchAsync(examAdmin, setup);
        var serial = $"{setup.Prefix}0001";
        var pdf = AnswerBookScan.Pdf(Book(setup, serial) with { PageBarcode = n => $"{serial}-{n + 1:00}" });
        var id = (await UploadAsync(examAdmin, batchId, ("book.pdf", pdf))).GetProperty("files")[0].GetProperty("answerBookId").GetInt32();
        await ConfirmCoverAsync(examAdmin, id, await WaitProcessedAsync(examAdmin, id), setup);
        var scanned = await OkJsonAsync(examAdmin.GetAsync($"/api/answer-books/{id}"));
        // A barcode read without enough confidence is typed from the printed number, as an operator would.
        if (scanned.GetProperty("status").GetString() == "barcodeVerificationPending")
        {
            await OkJsonAsync(examAdmin.PutAsync($"/api/answer-books/{id}/barcode", new { serial, reason = "Typed from the printed number.", rowVersion = scanned.GetProperty("rowVersion").GetString() }));
            scanned = await OkJsonAsync(examAdmin.GetAsync($"/api/answer-books/{id}"));
        }
        Assert.True("verified" == scanned.GetProperty("status").GetString(), scanned.GetRawText()[..Math.Min(1500, scanned.GetRawText().Length)]);
        await OkJsonAsync(approver.PostAsync($"/api/answer-books/{id}/approve", new { rowVersion = (await OkJsonAsync(examAdmin.GetAsync($"/api/answer-books/{id}"))).GetProperty("rowVersion").GetString() }));
        Assert.Equal("awaitingApproval", (await WaitEvaluatedAsync(examAdmin, id)).GetProperty("stage").GetString());

        var marking = await OkJsonAsync(examAdmin.GetAsync($"/api/marking/{id}"));
        foreach (var q in marking.GetProperty("questions").EnumerateArray())
        {
            var recommendation = q.GetProperty("recommendation");
            await OkJsonAsync(examAdmin.PutAsync($"/api/marking/{id}/questions/{q.GetProperty("id").GetInt32()}",
                new { marks = recommendation.GetProperty("recommendedMarks").GetDecimal(), recommendationId = recommendation.GetProperty("id").GetInt32() }));
        }
        await OkJsonAsync(approver.PostAsync($"/api/marking/{id}/approve", new { comment = "Checked." }));
        return id;
    }

    [Fact]
    public async Task Approved_marks_are_compiled_into_candidate_results_and_validated()
    {
        const string title = "Results test paper";
        var setup = await SeedAsync("91", rolls: ["241056", "241057"]);
        await AddQuestionsAsync(setup, title);
        await AddSerialsAsync(Admin, setup, 2);
        var examAdmin = await Api.CreateStaffAsync("res.admin");
        var approver = await Api.CreateApproverAsync("res.approver");
        var student = await Api.CreateReadyUserAsync("res.student", Student);
        var bookId = await ApprovedBookAsync(setup, title, examAdmin, approver);

        // 5.1: the approved mark is there, traceable to its sheet, book and approver; a student never sees it.
        Assert.Equal(Forbidden, (await student.GetAsync($"/api/results/approved-subject-marks?examinationId={setup.ExaminationId}")).StatusCode);
        var marks = await OkJsonAsync(examAdmin.GetAsync($"/api/results/approved-subject-marks?examinationId={setup.ExaminationId}"));
        var mark = Assert.Single(marks.GetProperty("items").EnumerateArray());
        Assert.Equal(("241056", 9m, 10m, bookId, "Test res.approver"), (mark.GetProperty("rollNumber").GetString(), mark.GetProperty("obtainedMarks").GetDecimal(),
            mark.GetProperty("paperMaximumMarks").GetDecimal(), mark.GetProperty("answerBookId").GetInt32(), mark.GetProperty("approvedBy").GetString()));
        var progress = Assert.Single((await OkJsonAsync(examAdmin.GetAsync($"/api/results/examinations/{setup.ExaminationId}/subject-progress"))).EnumerateArray());
        Assert.Equal((2, 1, 0, 1), (progress.GetProperty("registered").GetInt32(), progress.GetProperty("approved").GetInt32(), progress.GetProperty("pending").GetInt32(), progress.GetProperty("missing").GetInt32()));

        // 5.2: an Exam Admin compiles; the one with approved marks is complete, the other has none and stops the batch.
        Assert.Equal(Forbidden, (await student.PostAsync("/api/results/batches", new { examinationId = setup.ExaminationId })).StatusCode);
        var created = await OkJsonAsync(examAdmin.PostAsync("/api/results/batches", new { examinationId = setup.ExaminationId }));
        var batchId = created.GetProperty("id").GetInt32();
        await RefusedAsync(examAdmin.PostAsync("/api/results/batches", new { examinationId = setup.ExaminationId }), Conflict, "already covers");
        var batch = await OkJsonAsync(examAdmin.GetAsync($"/api/results/batches/{batchId}"));
        Assert.StartsWith("RES-", batch.GetProperty("number").GetString());
        Assert.Equal((2, 1, 0, false), (batch.GetProperty("candidates").GetInt32(), batch.GetProperty("completed").GetInt32(),
            batch.GetProperty("exceptions").GetInt32(), batch.GetProperty("validationPassed").GetBoolean()));
        Assert.Contains("Pass, fail and grades follow", batch.GetProperty("ruleNote").GetString());

        var candidates = (await OkJsonAsync(examAdmin.GetAsync($"/api/results/batches/{batchId}/candidates"))).GetProperty("items").EnumerateArray().ToList();
        var complete = candidates.Single(c => c.GetProperty("rollNumber").GetString() == "241056");
        Assert.Equal(("complete", 9m, 10m, 90m), (complete.GetProperty("status").GetString(), complete.GetProperty("obtainedMarks").GetDecimal(),
            complete.GetProperty("maximumMarks").GetDecimal(), complete.GetProperty("percentage").GetDecimal()));
        var missing = candidates.Single(c => c.GetProperty("rollNumber").GetString() == "241057");
        Assert.Equal(("pending", JsonValueKind.Null), (missing.GetProperty("status").GetString(), missing.GetProperty("obtainedMarks").ValueKind));
        var detail = await OkJsonAsync(examAdmin.GetAsync($"/api/results/batches/{batchId}/candidates/{complete.GetProperty("id").GetInt32()}"));
        var subject = Assert.Single(detail.GetProperty("subjects").EnumerateArray());
        Assert.Equal(("approved", bookId), (subject.GetProperty("status").GetString(), subject.GetProperty("answerBookId").GetInt32()));
        Assert.NotEqual(JsonValueKind.Null, subject.GetProperty("markSheetId").ValueKind);

        // 5.3: the missing subject is the one exception, by category and roll number.
        var exceptions = (await OkJsonAsync(examAdmin.GetAsync($"/api/results/batches/{batchId}/exceptions"))).GetProperty("items").EnumerateArray().ToList();
        var missingMarks = Assert.Single(exceptions);
        Assert.Equal(("missingSubjectMarks", "241057", setup.SubjectCode), (missingMarks.GetProperty("category").GetString(),
            missingMarks.GetProperty("rollNumber").GetString(), missingMarks.GetProperty("subjectCode").GetString()));
        var checks = batch.GetProperty("checks").EnumerateArray().ToDictionary(c => c.GetProperty("key").GetString()!, c => c.GetProperty("failed").GetInt32());
        Assert.Equal(7, checks.Count);
        Assert.Equal(1, checks["subjectMarks"]);

        // A changed mark sheet or a tampered total is found, never silently used.
        await Api.QueryAsync(db => db.CandidateResults.Where(r => r.BatchId == batchId && r.Status == CandidateResultStatus.Complete).ExecuteUpdateAsync(s => s.SetProperty(r => r.ObtainedMarks, 10)));
        Assert.Equal(NoContent, (await examAdmin.PostAsync($"/api/results/batches/{batchId}/validate")).StatusCode);
        exceptions = (await OkJsonAsync(examAdmin.GetAsync($"/api/results/batches/{batchId}/exceptions?category=calculationMismatch"))).GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(exceptions, x => x.GetProperty("rollNumber").GetString() == "241056");

        // Written-paper marks only (user decision): a subject worth more than its paper is incomplete, not passed through.
        await Api.QueryAsync(db => db.ExaminationSubjects.Where(es => es.ExaminationId == setup.ExaminationId).ExecuteUpdateAsync(s => s.SetProperty(es => es.MaximumMarks, 100)));
        var version = (await OkJsonAsync(examAdmin.GetAsync($"/api/results/batches/{batchId}"))).GetProperty("rowVersion").GetString();
        await RefusedAsync(examAdmin.PostAsync($"/api/results/batches/{batchId}/recompile", new { rowVersion = "AAAAAAAAAAA=" }), Conflict, "changed by someone else");
        Assert.Equal(NoContent, (await examAdmin.PostAsync($"/api/results/batches/{batchId}/recompile", new { rowVersion = version })).StatusCode);
        exceptions = (await OkJsonAsync(examAdmin.GetAsync($"/api/results/batches/{batchId}/exceptions?category=missingComponent"))).GetProperty("items").EnumerateArray().ToList();
        Assert.Contains("not in GradeX yet", Assert.Single(exceptions).GetProperty("message").GetString());
        Assert.Equal(0, (await OkJsonAsync(examAdmin.GetAsync($"/api/results/batches/{batchId}/exceptions?category=calculationMismatch"))).GetProperty("totalCount").GetInt32());

        // Back to the paper's own maximum, recompiled, the complete candidate is clean again; the export says it is provisional.
        await Api.QueryAsync(db => db.ExaminationSubjects.Where(es => es.ExaminationId == setup.ExaminationId).ExecuteUpdateAsync(s => s.SetProperty(es => es.MaximumMarks, 10)));
        version = (await OkJsonAsync(examAdmin.GetAsync($"/api/results/batches/{batchId}"))).GetProperty("rowVersion").GetString();
        Assert.Equal(NoContent, (await examAdmin.PostAsync($"/api/results/batches/{batchId}/recompile", new { rowVersion = version })).StatusCode);
        batch = await OkJsonAsync(examAdmin.GetAsync($"/api/results/batches/{batchId}"));
        Assert.Equal(1, batch.GetProperty("exceptions").GetInt32() + batch.GetProperty("pending").GetInt32());
        var csv = await (await examAdmin.GetAsync($"/api/results/batches/{batchId}/export")).Content.ReadAsStringAsync();
        Assert.Contains("PROVISIONAL RESULTS, NOT OFFICIAL", csv);
        Assert.Contains("\"241056\"", csv);

        // Discarding needs a reason and frees the examination for a new batch; the history keeps every step.
        version = batch.GetProperty("rowVersion").GetString();
        await RefusedAsync(examAdmin.PostAsync($"/api/results/batches/{batchId}/discard", new { reason = " ", rowVersion = version }), BadRequest, "Say why");
        Assert.Equal(NoContent, (await examAdmin.PostAsync($"/api/results/batches/{batchId}/discard", new { reason = "Compiled before the last books were approved.", rowVersion = version })).StatusCode);
        Assert.Equal(Created, (await examAdmin.PostAsync("/api/results/batches", new { examinationId = setup.ExaminationId })).StatusCode);
        var actions = await Api.QueryAsync(db => db.AuditLogs.Where(a => a.EntityType == nameof(ResultBatch) && a.EntityId == batchId.ToString()).Select(a => a.Action).ToListAsync());
        Assert.Equal(["Results.Compiled", "Results.Validated", "Results.Recompiled", "Results.Recompiled", "Results.Exported", "Results.Discarded"], actions);
    }
}
