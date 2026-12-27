using System.Text.Json;
using GradeX.Domain.Academics;
using GradeX.Domain.Scanning;
using GradeX.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using static System.Net.HttpStatusCode;

namespace GradeX.IntegrationTests;

/// <summary>Phase 3: scanning, PBTE record verification, booklet assembly, exceptions and approval.</summary>
[Collection("api")]
public partial class ScanningTests(ApiFixture api) : ApiTest(api)
{
    private ApiUser Admin => Api.Admin;

    private sealed record Setup(int ExaminationId, int PaperId, string SubjectCode, string Prefix);

    /// <summary>
    /// An active examination with one approved paper, registered candidates and, when asked, an approved answer key and
    /// rubric: the Phase 2 records scanning depends on, stored directly to keep the test short.
    /// </summary>
    private async Task<Setup> SeedAsync(string suffix, bool approvedMarking = true, ExaminationStatus status = ExaminationStatus.InProgress, params string[] rolls)
    {
        var adminId = await Api.UserIdAsync("superadmin");
        var code = $"MATH-1{suffix}";
        var ids = await Api.QueryAsync(async db =>
        {
            var session = await db.AcademicSessions.FirstOrDefaultAsync(s => s.Name == "Scanning 2025-2026")
                ?? new AcademicSession { Name = "Scanning 2025-2026", StartDate = new(2025, 9, 1), EndDate = new(2026, 8, 31) };
            var technology = await db.Technologies.FirstOrDefaultAsync(t => t.Code == "SELT") ?? new Technology { Code = "SELT", Name = "Electrical Technology" };
            var subject = new Subject { Code = code, Name = "Applied Mathematics-I", MaximumMarks = 100, PassingMarks = 40, Technologies = [new TechnologySubject { Technology = technology }] };
            var examination = new Examination
            {
                Code = $"SCAN-{suffix}", Name = "DAE Annual 2026", AcademicSession = session, StartDate = new(2026, 6, 1), EndDate = new(2026, 6, 30), Status = status
            };
            var examinationSubject = new ExaminationSubject { Examination = examination, Technology = technology, Subject = subject, MaximumMarks = 100, PassingMarks = 40 };
            var paper = new Paper
            {
                Examination = examination, Subject = subject, Title = "Applied Mathematics-I, Paper A", PaperType = "A", ExamDate = new(2026, 6, 15),
                StartTime = new(9, 0), DurationMinutes = 180
            };
            var version = new PaperVersion { Paper = paper, VersionNumber = 1, Status = DocumentStatus.Approved, TotalMarks = 60, DurationMinutes = 180, ApprovedAt = DateTime.UtcNow, ApprovedBy = adminId };
            db.PaperVersions.Add(version);
            if (approvedMarking)
            {
                db.AnswerKeys.Add(new AnswerKey { PaperVersion = version, VersionNumber = 1, Status = DocumentStatus.Approved, ApprovedAt = DateTime.UtcNow, ApprovedBy = adminId });
                db.MarkingRubrics.Add(new MarkingRubric { PaperVersion = version, VersionNumber = 1, Status = DocumentStatus.Approved, ApprovedAt = DateTime.UtcNow, ApprovedBy = adminId });
            }
            foreach (var roll in rolls.Length == 0 ? ["241056"] : rolls)
                db.ExamRegistrations.Add(new ExamRegistration
                {
                    Examination = examination, Technology = technology, RollNumber = roll, Status = RegistrationStatus.Registered,
                    Candidate = new Candidate { RegistrationNumber = $"REG-{suffix}-{roll}", FullName = $"Candidate {roll}", FatherName = "Imran Khan", Technology = technology },
                    Subjects = [new RegistrationSubject { ExaminationSubject = examinationSubject }]
                });
            await db.SaveChangesAsync();
            return (examination.Id, paper.Id);
        });
        return new Setup(ids.Item1, ids.Item2, code, $"7{suffix}");
    }

    private AnswerBookContent Book(Setup setup, string serial, string roll = "241056", string paper = "A") =>
        new(Barcode: serial, RollNumber: roll, RollNumberInWords: string.Join(' ', roll.Select(d => new[] { "Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine" }[d - '0'])),
            SubjectWithCode: $"Applied Mathematics {setup.SubjectCode}", Technology: "Electrical", PaperType: paper);

    private static async Task<JsonElement> OkJsonAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
        return body.Length == 0 ? default : JsonDocument.Parse(body).RootElement;
    }

    private static async Task RefusedAsync(Task<HttpResponseMessage> request, System.Net.HttpStatusCode status, string because)
    {
        var response = await request;
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(status == response.StatusCode, $"{response.StatusCode}: {body}");
        Assert.Contains(because, body);
    }

    private static async Task<JsonElement> UploadAsync(ApiUser user, int batchId, params (string Name, byte[] Content)[] files)
    {
        using var form = new MultipartFormDataContent();
        foreach (var (name, content) in files) form.Add(new ByteArrayContent(content), "files", name);
        form.Add(new StringContent("false"), "combineImages");
        return await OkJsonAsync(user.Http.PostAsync($"/api/scanning/batches/{batchId}/files", form));
    }

    private static async Task<JsonElement> WaitProcessedAsync(ApiUser user, int bookId)
    {
        for (var i = 0; i < 600; i++)
        {
            var book = await OkJsonAsync(user.GetAsync($"/api/answer-books/{bookId}"));
            if (book.GetProperty("status").GetString() is not ("uploaded" or "processing")) return book;
            await Task.Delay(200);
        }
        throw new TimeoutException("The answer book was not processed in time.");
    }

    private async Task<int> OpenBatchAsync(ApiUser user, Setup setup)
    {
        var batch = (await OkJsonAsync(user.PostAsync("/api/scanning/batches", new { examinationId = setup.ExaminationId, paperId = setup.PaperId, scanDate = "2026-06-20", centre = "Lahore-01" })))
            .GetProperty("id").GetInt32();
        await OkJsonAsync(user.PostAsync($"/api/scanning/batches/{batch}/open"));
        return batch;
    }

    private async Task AddSerialsAsync(ApiUser user, Setup setup, int count = 20) =>
        await OkJsonAsync(user.PostAsync("/api/scanning/barcodes/range", new { examinationId = setup.ExaminationId, prefix = setup.Prefix, first = 1, last = count, width = 4 }));

    private static JsonElement Cover(JsonElement book, string field) => book.GetProperty("coverFields").EnumerateArray().Single(f => f.GetProperty("field").GetString() == field);

    /// <summary>The operator confirms every cover field against the physical cover, entering the official spelling.</summary>
    private static Task<JsonElement> ConfirmCoverAsync(ApiUser user, int bookId, JsonElement book, Setup setup, string roll = "241056", string paper = "A") =>
        OkJsonAsync(user.PutAsync($"/api/answer-books/{bookId}/cover", new
        {
            fields = new object[]
            {
                new { field = "rollNumber", value = roll, isConfirmed = true },
                new { field = "examinationName", value = "DAE Annual 2026", isConfirmed = true },
                new { field = "examDate", value = "15-06-2026", isConfirmed = true },
                new { field = "subjectName", value = "Applied Mathematics", isConfirmed = true },
                new { field = "subjectCode", value = setup.SubjectCode, isConfirmed = true },
                new { field = "technology", value = "Electrical", isConfirmed = true },
                new { field = "paperType", value = paper, isConfirmed = true }
            },
            reason = "Compared with the physical cover.", rowVersion = book.GetProperty("rowVersion").GetString()
        }));

    [Fact]
    public async Task Answer_book_goes_from_scan_through_verification_and_approval_to_ready_for_ai_evaluation()
    {
        var setup = await SeedAsync("42", rolls: ["241056", "241057"]);
        var checker = await Api.CreateApproverAsync("scan.checker");
        await AddSerialsAsync(checker, setup);

        // 1-2. The scanning operator signs in and creates a batch for a configured examination and paper.
        var operator_ = await Api.CreateStaffAsync("scan.operator");
        var options = await OkJsonAsync(operator_.GetAsync("/api/scanning/batches/options"));
        Assert.Contains(options.EnumerateArray(), e => e.GetProperty("id").GetInt32() == setup.ExaminationId
            && e.GetProperty("papers").EnumerateArray().Any(p => p.GetProperty("id").GetInt32() == setup.PaperId));
        var batchId = await OpenBatchAsync(operator_, setup);
        var batch = await OkJsonAsync(operator_.GetAsync($"/api/scanning/batches/{batchId}"));
        Assert.StartsWith("BTH-2026-", batch.GetProperty("batchNumber").GetString());
        Assert.Equal(setup.SubjectCode, batch.GetProperty("subjectCode").GetString());
        Assert.Equal("Test scan.operator", batch.GetProperty("operator").GetString());

        // 3-4. Upload the scanned book; its pages are counted.
        var serial = $"{setup.Prefix}0001";
        var pdf = AnswerBookScan.Pdf(Book(setup, serial));
        var upload = await UploadAsync(operator_, batchId, ("book-0001.pdf", pdf));
        Assert.Equal(1, upload.GetProperty("accepted").GetInt32());
        var file = upload.GetProperty("files")[0];
        Assert.Equal(10, file.GetProperty("pageCount").GetInt32());
        var id = file.GetProperty("answerBookId").GetInt32();
        Assert.StartsWith("AB-", file.GetProperty("answerBookCode").GetString());

        // 5-8. Barcode read and found in the inventory; cover read and filled in; low-confidence values wait for the operator.
        var book = await WaitProcessedAsync(operator_, id);
        Assert.Equal(serial, book.GetProperty("barcodeSerial").GetString());
        Assert.Equal("valid", book.GetProperty("barcodeValidation").GetString());
        Assert.Equal("241056", Cover(book, "rollNumber").GetProperty("value").GetString());
        Assert.False(Cover(book, "rollNumber").GetProperty("needsReview").GetBoolean());
        Assert.Equal("Present", Cover(book, "candidateSignature").GetProperty("value").GetString());
        Assert.True(Cover(book, "rollNumber").GetProperty("hasImage").GetBoolean());
        Assert.Equal("image/png", (await operator_.GetAsync($"/api/answer-books/{id}/cover/rollNumber/image")).Content.Headers.ContentType?.MediaType);
        Assert.Equal("coverVerificationPending", book.GetProperty("status").GetString());

        // 9-11. The operator checks the cover; the candidate is found by roll number and every record matches.
        await ConfirmCoverAsync(operator_, id, book, setup);
        book = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{id}"));
        Assert.Equal("Candidate 241056", book.GetProperty("candidateName").GetString());
        Assert.Equal($"REG-42-241056", book.GetProperty("registrationNumber").GetString());
        Assert.Equal("passed", book.GetProperty("verification").GetProperty("outcome").GetString());
        Assert.All(book.GetProperty("verification").GetProperty("checks").EnumerateArray(), c => Assert.Equal("passed", c.GetProperty("result").GetString()));
        Assert.Equal(6, book.GetProperty("verification").GetProperty("checks").GetArrayLength());

        // 12. The booklet links barcode, candidate, registration, paper version, batch and file.
        Assert.True(book.GetProperty("barcodeInventoryId").GetInt32() > 0);
        Assert.True(book.GetProperty("registrationSubjectId").GetInt32() > 0);
        Assert.Equal(1, book.GetProperty("paperVersionNumber").GetInt32());
        Assert.Equal(batchId, book.GetProperty("batchId").GetInt32());
        Assert.Equal(64, book.GetProperty("files")[0].GetProperty("sha256").GetString()!.Length);

        // 13. Pages: 10 received, 5 written, 5 blank, 0 unaccounted.
        var pages = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{id}/pages"));
        Assert.Equal((10, 5, 5, 0), (pages.GetProperty("received").GetInt32(), pages.GetProperty("written").GetInt32(), pages.GetProperty("blank").GetInt32(), pages.GetProperty("unaccounted").GetInt32()));
        Assert.Equal("complete", pages.GetProperty("status").GetString());
        var firstPage = pages.GetProperty("pages")[0].GetProperty("id").GetInt32();
        Assert.Equal("image/jpeg", (await operator_.GetAsync($"/api/answer-books/{id}/pages/{firstPage}/thumbnail")).Content.Headers.ContentType?.MediaType);
        Assert.Equal("image/png", (await operator_.GetAsync($"/api/answer-books/{id}/pages/{firstPage}/image")).Content.Headers.ContentType?.MediaType);
        Assert.Equal("verified", book.GetProperty("status").GetString());

        // 14-16. A second book with unusual pages and the wrong paper letter: anomalies and exceptions are raised.
        var second = AnswerBookScan.Pdf(Book(setup, $"{setup.Prefix}0002", "241057", paper: "B") with { DuplicatePages = [2], MarkedPages = [6] });
        var secondId = (await UploadAsync(operator_, batchId, ("book-0002.pdf", second))).GetProperty("files")[0].GetProperty("answerBookId").GetInt32();
        var other = await WaitProcessedAsync(operator_, secondId);
        await ConfirmCoverAsync(operator_, secondId, other, setup, "241057", "B");
        other = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{secondId}"));
        Assert.Equal("exception", other.GetProperty("status").GetString());
        var exceptions = await OkJsonAsync(operator_.GetAsync($"/api/answer-book-exceptions?answerBookId={secondId}"));
        var types = exceptions.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("type").GetString()).ToList();
        Assert.Contains("paperMismatch", types);
        Assert.Contains("duplicatePage", types);
        Assert.Contains("uncertainPage", types);
        var inventory = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{secondId}/pages"));
        Assert.Equal(11, inventory.GetProperty("received").GetInt32());
        Assert.Equal(2, inventory.GetProperty("unaccounted").GetInt32());
        Assert.Equal("uncertain", inventory.GetProperty("status").GetString());

        // 17. Resolve: pages are settled by the operator; the critical mismatch needs higher authority and a reason.
        foreach (var page in inventory.GetProperty("pages").EnumerateArray().Where(p => !p.GetProperty("isAccountedFor").GetBoolean()))
            await OkJsonAsync(operator_.PostAsync($"/api/answer-books/{secondId}/pages/{page.GetProperty("id").GetInt32()}/classification", new
            {
                classification = page.GetProperty("classification").GetString() == "suspectedDuplicate" ? "suspectedDuplicate" : "blank",
                reason = "Looked at the page: a rescan of the previous sheet, or a pen slip on a blank page."
            }));
        var mismatch = exceptions.GetProperty("items").EnumerateArray().Single(e => e.GetProperty("type").GetString() == "paperMismatch");
        Assert.Equal("critical", mismatch.GetProperty("severity").GetString());
        await OkJsonAsync(checker.PostAsync($"/api/answer-book-exceptions/{mismatch.GetProperty("id").GetInt32()}/accept",
            new { reason = "The centre confirms the candidate sat paper A and wrote B by mistake." }));
        other = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{secondId}"));
        Assert.True("verified" == other.GetProperty("status").GetString(), other.GetRawText());
        Assert.Equal(0, (await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{secondId}/pages"))).GetProperty("unaccounted").GetInt32());

        // 18. Approval by a second person: the operator may not approve, and neither may the checker who settled an exception.
        Assert.Equal(Forbidden, (await operator_.PostAsync($"/api/answer-books/{id}/approve", new { rowVersion = book.GetProperty("rowVersion").GetString() })).StatusCode);
        var checklist = await OkJsonAsync(checker.GetAsync($"/api/answer-books/{secondId}/checklist"));
        Assert.Equal(12, checklist.GetProperty("items").GetArrayLength());
        Assert.True(checklist.GetProperty("isMaker").GetBoolean());
        await RefusedAsync(checker.PostAsync($"/api/answer-books/{secondId}/approve", new { rowVersion = other.GetProperty("rowVersion").GetString() }), Forbidden, "someone else must approve");
        await OkJsonAsync(Admin.PostAsync($"/api/answer-books/{secondId}/approve", new { rowVersion = other.GetProperty("rowVersion").GetString() }));

        checklist = await OkJsonAsync(checker.GetAsync($"/api/answer-books/{id}/checklist"));
        Assert.True(checklist.GetProperty("canApprove").GetBoolean(), checklist.GetRawText());
        Assert.All(checklist.GetProperty("items").EnumerateArray(), i => Assert.True(i.GetProperty("passed").GetBoolean(), i.GetRawText()));
        var approved = await OkJsonAsync(checker.PostAsync($"/api/answer-books/{id}/approve", new { comment = "Checked against the PBTE records.", rowVersion = book.GetProperty("rowVersion").GetString() }));

        // 19-20. With an approved answer key and rubric, the book is handed to AI evaluation and listed.
        Assert.Equal("readyForEvaluation", approved.GetProperty("status").GetString());
        var ready = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/ready?status=readyForEvaluation&examinationId={setup.ExaminationId}"));
        Assert.Equal(2, ready.GetProperty("totalCount").GetInt32());
        Assert.Contains(ready.GetProperty("items").EnumerateArray(), b => b.GetProperty("id").GetInt32() == id && b.GetProperty("rollNumber").GetString() == "241056");
        var dashboard = await OkJsonAsync(operator_.GetAsync($"/api/scanning/dashboard?examinationId={setup.ExaminationId}"));
        Assert.Equal(2, dashboard.GetProperty("kpis").GetProperty("readyForAi").GetInt32());
        Assert.Contains(dashboard.GetProperty("recentActivity").EnumerateArray(), a => a.GetProperty("action").GetString() == "AnswerBook.Approved");

        // Approved books can no longer change, and their history cannot be rewritten.
        await RefusedAsync(operator_.PostAsync($"/api/answer-books/{id}/verify"), UnprocessableEntity, "approved");
        Assert.Contains("cannot be changed or deleted", (await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db =>
            db.Database.ExecuteSqlRawAsync("UPDATE CoverFieldCorrections SET NewValue = 'x' WHERE AnswerBookId = {0}", id)))).Message);
        Assert.Contains("cannot be changed or deleted", (await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db =>
            db.Database.ExecuteSqlRawAsync("DELETE BookletApprovalRecords WHERE AnswerBookId = {0}", id)))).Message);
        var history = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{id}/history"));
        Assert.Contains(history.GetProperty("coverChanges").EnumerateArray(), c => c.GetProperty("type").GetString() == "confirmed" && c.GetProperty("userName").GetString() == "Test scan.operator");
        Assert.Contains(history.GetProperty("approvals").EnumerateArray(), a => a.GetProperty("decision").GetString() == "approved");
    }

    [Fact]
    public async Task Barcodes_must_be_issued_for_the_examination_and_used_once()
    {
        var setup = await SeedAsync("43", rolls: ["241056", "241058"]);
        await AddSerialsAsync(Admin, setup, 5);
        var operator_ = await Api.CreateStaffAsync("scan.barcodes");
        var batchId = await OpenBatchAsync(operator_, setup);

        // A serial outside the inventory holds the book; typing the right one from the book clears it.
        var unknown = AnswerBookScan.Pdf(Book(setup, "ZZ9999"));
        var id = (await UploadAsync(operator_, batchId, ("unknown.pdf", unknown))).GetProperty("files")[0].GetProperty("answerBookId").GetInt32();
        var book = await WaitProcessedAsync(operator_, id);
        Assert.Equal("notInInventory", book.GetProperty("barcodeValidation").GetString());
        Assert.Equal("exception", book.GetProperty("status").GetString());
        var entered = await OkJsonAsync(operator_.PutAsync($"/api/answer-books/{id}/barcode", new { serial = $"{setup.Prefix.ToLowerInvariant()}0001", reason = "Typed from the printed number.", rowVersion = book.GetProperty("rowVersion").GetString() }));
        Assert.Equal("valid", entered.GetProperty("validation").GetString());
        book = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{id}"));
        Assert.Equal($"{setup.Prefix}0001", book.GetProperty("barcodeSerial").GetString());
        Assert.NotEqual("exception", book.GetProperty("status").GetString());

        // The same file cannot be uploaded twice.
        var again = await UploadAsync(operator_, batchId, ("unknown-again.pdf", unknown));
        Assert.Equal(1, again.GetProperty("failed").GetInt32());
        Assert.Contains("already uploaded", again.GetProperty("files")[0].GetProperty("error").GetString());

        // A second book carrying the same barcode is held as a duplicate in the batch; rejecting it frees nothing it held.
        var twin = AnswerBookScan.Pdf(Book(setup, $"{setup.Prefix}0001", "241058"));
        var twinId = (await UploadAsync(operator_, batchId, ("twin.pdf", twin))).GetProperty("files")[0].GetProperty("answerBookId").GetInt32();
        var twinBook = await WaitProcessedAsync(operator_, twinId);
        Assert.Equal("duplicateInBatch", twinBook.GetProperty("barcodeValidation").GetString());
        Assert.Equal("exception", twinBook.GetProperty("status").GetString());
        await RefusedAsync(Admin.PostAsync($"/api/scanning/barcodes/{await Api.QueryAsync(db => db.BarcodeInventory.Where(b => b.Serial == $"{setup.Prefix}0001").Select(b => b.Id).SingleAsync())}/void",
            new { reason = "Printed twice." }), UnprocessableEntity, "belongs to answer book");
        await OkJsonAsync(Admin.PostAsync($"/api/answer-books/{twinId}/reject", new { reason = "Second scan of a book with a damaged label.", rowVersion = twinBook.GetProperty("rowVersion").GetString() }));
        Assert.Equal("rejected", (await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{twinId}"))).GetProperty("status").GetString());
        var summary = (await OkJsonAsync(operator_.GetAsync("/api/scanning/barcodes/summary"))).EnumerateArray()
            .Single(s => s.GetProperty("examinationId").GetInt32() == setup.ExaminationId);
        Assert.Equal((5, 1, 0), (summary.GetProperty("issued").GetInt32(), summary.GetProperty("used").GetInt32(), summary.GetProperty("voided").GetInt32()));

        // Serials of another examination are refused, and the inventory lists who uses each one.
        var otherSetup = await SeedAsync("44");
        await RefusedAsync(Admin.PostAsync("/api/scanning/barcodes/range", new { examinationId = otherSetup.ExaminationId, prefix = setup.Prefix, first = 1, last = 2, width = 4 }), OK, "another examination");
        var listed = await OkJsonAsync(Admin.GetAsync($"/api/scanning/barcodes?examinationId={setup.ExaminationId}&used=true"));
        Assert.Equal(book.GetProperty("code").GetString(), listed.GetProperty("items")[0].GetProperty("answerBookCode").GetString());
        var csv = "Serial,Centre\nCSV-0001,\nCSV-0001,\n,\n";
        using var form = new MultipartFormDataContent { { new StringContent(setup.ExaminationId.ToString()), "examinationId" }, { new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(csv)), "file", "serials.csv" } };
        var imported = await OkJsonAsync(Admin.Http.PostAsync("/api/scanning/barcodes/import", form));
        Assert.Equal((1, 1), (imported.GetProperty("added").GetInt32(), imported.GetProperty("failed").GetInt32()));
    }

    [Fact]
    public async Task Batches_need_an_active_examination_and_an_approved_paper()
    {
        var setup = await SeedAsync("45", status: ExaminationStatus.Scheduled);
        var operator_ = await Api.CreateStaffAsync("scan.batches");
        await RefusedAsync(operator_.PostAsync("/api/scanning/batches", new { examinationId = setup.ExaminationId, paperId = setup.PaperId, scanDate = "2026-06-20" }),
            UnprocessableEntity, "not active");
        Assert.DoesNotContain((await OkJsonAsync(operator_.GetAsync("/api/scanning/batches/options"))).EnumerateArray(), e => e.GetProperty("id").GetInt32() == setup.ExaminationId);

        var active = await SeedAsync("46");
        var batch = (await OkJsonAsync(operator_.PostAsync("/api/scanning/batches", new { examinationId = active.ExaminationId, paperId = active.PaperId, scanDate = "2026-06-20" })))
            .GetProperty("id").GetInt32();
        using (var form = new MultipartFormDataContent { { new ByteArrayContent(AnswerBookScan.Pdf(Book(active, "X1"))), "files", "a.pdf" } })
            await RefusedAsync(operator_.Http.PostAsync($"/api/scanning/batches/{batch}/files", form), UnprocessableEntity, "Open the batch");
        await OkJsonAsync(operator_.PostAsync($"/api/scanning/batches/{batch}/open"));
        var result = await UploadAsync(operator_, batch, ("notes.pdf", "not a scan"u8.ToArray()), ("book.pdf", AnswerBookScan.Pdf(Book(active, "X2"))));
        Assert.Equal((1, 1), (result.GetProperty("accepted").GetInt32(), result.GetProperty("failed").GetInt32()));
        Assert.Contains("PDF, JPG or PNG", result.GetProperty("files")[0].GetProperty("error").GetString());
        await WaitProcessedAsync(operator_, result.GetProperty("files")[1].GetProperty("answerBookId").GetInt32());
        await OkJsonAsync(operator_.PostAsync($"/api/scanning/batches/{batch}/close"));
        await RefusedAsync(operator_.PutAsync($"/api/scanning/batches/{batch}", new { paperId = active.PaperId, scanDate = "2026-06-21", rowVersion = (await OkJsonAsync(operator_.GetAsync($"/api/scanning/batches/{batch}"))).GetProperty("rowVersion").GetString() }),
            UnprocessableEntity, "Only a draft batch");

        // Students cannot see scanning at all; scanned books are confidential.
        var examiner = await Api.CreateReadyUserAsync("scan.examiner", Student);
        Assert.Equal(Forbidden, (await examiner.GetAsync("/api/scanning/batches")).StatusCode);
        Assert.Equal(Forbidden, (await examiner.GetAsync($"/api/answer-books/{result.GetProperty("files")[1].GetProperty("answerBookId").GetInt32()}")).StatusCode);
    }

    [Fact]
    public async Task Approved_books_wait_for_the_marking_package_before_hand_over()
    {
        var setup = await SeedAsync("47", approvedMarking: false);
        await AddSerialsAsync(Admin, setup, 2);
        var operator_ = await Api.CreateStaffAsync("scan.handover");
        var batchId = await OpenBatchAsync(operator_, setup);
        var id = (await UploadAsync(operator_, batchId, ("book.pdf", AnswerBookScan.Pdf(Book(setup, $"{setup.Prefix}0001"))))).GetProperty("files")[0].GetProperty("answerBookId").GetInt32();
        var book = await WaitProcessedAsync(operator_, id);
        await ConfirmCoverAsync(operator_, id, book, setup);
        book = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{id}"));
        var approved = await OkJsonAsync(Admin.PostAsync($"/api/answer-books/{id}/approve", new { rowVersion = book.GetProperty("rowVersion").GetString() }));
        Assert.Equal("approved", approved.GetProperty("status").GetString());
        Assert.Contains("answer key", (await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{id}"))).GetProperty("statusReason").GetString());

        var adminId = await Api.UserIdAsync("superadmin");
        await Api.QueryAsync(async db =>
        {
            var version = await db.PaperVersions.SingleAsync(v => v.PaperId == setup.PaperId);
            db.AnswerKeys.Add(new AnswerKey { PaperVersionId = version.Id, VersionNumber = 1, Status = DocumentStatus.Approved, ApprovedAt = DateTime.UtcNow, ApprovedBy = adminId });
            db.MarkingRubrics.Add(new MarkingRubric { PaperVersionId = version.Id, VersionNumber = 1, Status = DocumentStatus.Approved, ApprovedAt = DateTime.UtcNow, ApprovedBy = adminId });
            return await db.SaveChangesAsync();
        });
        Assert.Equal(1, (await OkJsonAsync(Admin.PostAsync($"/api/answer-books/ready/hand-over?paperId={setup.PaperId}"))).GetProperty("moved").GetInt32());
        Assert.Equal("readyForEvaluation", (await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{id}"))).GetProperty("status").GetString());
        Assert.Equal(AnswerBookStatus.ReadyForEvaluation, await Api.QueryAsync(db => db.AnswerBooks.Where(b => b.Id == id).Select(b => b.Status).SingleAsync()));
    }

    private static async Task<JsonElement> UploadFilesAsync(ApiUser user, string url, params (string Name, byte[] Content)[] files)
    {
        using var form = new MultipartFormDataContent();
        foreach (var (name, content) in files) form.Add(new ByteArrayContent(content), "files", name);
        return await OkJsonAsync(user.Http.PostAsync(url, form));
    }

    private static async Task<JsonElement> WaitSortedAsync(ApiUser user, int batchId)
    {
        for (var i = 0; i < 600; i++)
        {
            var pages = await OkJsonAsync(user.GetAsync($"/api/scanning/batches/{batchId}/answer-pages"));
            if (pages.GetProperty("piles").EnumerateArray().All(p => p.GetProperty("status").GetString() is "sorted" or "failed")) return pages;
            await Task.Delay(200);
        }
        throw new TimeoutException("The pile was not sorted in time.");
    }

    [Fact]
    public async Task First_pages_and_answer_pages_are_scanned_separately_and_joined_by_barcode()
    {
        var setup = await SeedAsync("48", rolls: ["241056", "241057", "241058"]);
        await AddSerialsAsync(Admin, setup, 5);
        var operator_ = await Api.CreateStaffAsync("scan.steps");
        var batchId = await OpenBatchAsync(operator_, setup);
        AnswerBookContent Content(int n, string roll) =>
            Book(setup, $"{setup.Prefix}000{n}", roll) with { WrittenInsidePages = 2, BlankInsidePages = 1, PageBarcode = page => $"{setup.Prefix}000{n}-{page + 1:00}" };
        AnswerBookContent[] books = [Content(1, "241056"), Content(2, "241057"), Content(3, "241058")];

        // Step 1: a stack of two first pages starts two books; their barcode and cover are read, and they wait for their answer pages.
        var first = await UploadFilesAsync(operator_, $"/api/scanning/batches/{batchId}/first-pages", ("covers.pdf", AnswerBookScan.FirstPagesPdf(books[0], books[1])));
        Assert.Equal(2, first.GetProperty("accepted").GetInt32());
        var ids = first.GetProperty("files").EnumerateArray().Select(f => f.GetProperty("answerBookId").GetInt32()).ToArray();
        var one = await WaitProcessedAsync(operator_, ids[0]);
        var two = await WaitProcessedAsync(operator_, ids[1]);
        Assert.Equal($"{setup.Prefix}0001", one.GetProperty("barcodeSerial").GetString());
        Assert.Equal($"{setup.Prefix}0002", two.GetProperty("barcodeSerial").GetString());
        Assert.Equal("241056", Cover(one, "rollNumber").GetProperty("value").GetString());
        await ConfirmCoverAsync(operator_, ids[0], one, setup);
        one = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{ids[0]}"));
        Assert.True("awaitingAnswerPages" == one.GetProperty("status").GetString(), one.GetRawText());
        Assert.Equal(1, one.GetProperty("pageCount").GetInt32());

        // Step 2: a pile mixing both books out of order, a page of a book not scanned yet, and a page without a barcode.
        var stray = Book(setup, "X") with { WrittenInsidePages = 1, BlankInsidePages = 0 };
        var pile = AnswerBookScan.AnswerPagesPdf([books[0], books[1], books[2], stray], [(1, 2), (0, 3), (0, 1), (2, 1), (1, 1), (0, 2), (3, 1)]);
        var piles = await Api.CreateStaffAsync("scan.piles");
        Assert.Equal(1, (await UploadFilesAsync(piles, $"/api/scanning/batches/{batchId}/answer-piles", ("pile.pdf", pile))).GetProperty("accepted").GetInt32());
        var sorted = await WaitSortedAsync(operator_, batchId);
        var summary = sorted.GetProperty("piles")[0];
        Assert.True(summary.GetProperty("sorted").GetInt32() == 5, sorted.GetRawText());
        var unmatched = sorted.GetProperty("unmatched").EnumerateArray().ToList();
        Assert.Equal(2, unmatched.Count);
        Assert.Contains(unmatched, u => u.GetProperty("reason").GetString()!.Contains("step 1"));
        Assert.Contains(unmatched, u => u.GetProperty("reason").GetString()!.Contains("No barcode"));

        // Each book gets its pages after the first page, in page-number order, whatever order they were scanned in.
        one = await WaitProcessedAsync(operator_, ids[0]);
        var pages = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{ids[0]}/pages"));
        Assert.Equal(4, pages.GetProperty("received").GetInt32());
        Assert.Equal(new[] { 2, 3, 4 }, pages.GetProperty("pages").EnumerateArray().Skip(1).Select(x => x.GetProperty("barcodePageNumber").GetInt32()));
        Assert.True(pages.GetProperty("pages")[0].GetProperty("isCover").GetBoolean());
        Assert.NotEqual("awaitingAnswerPages", one.GetProperty("status").GetString());

        // The third book's first page arrives later: sorting again finds its page. The page without a barcode is set aside with a reason.
        var third = (await UploadFilesAsync(operator_, $"/api/scanning/batches/{batchId}/first-pages", ("cover-3.jpg", AnswerBookScan.CoverJpeg(books[2]))))
            .GetProperty("files")[0].GetProperty("answerBookId").GetInt32();
        await WaitProcessedAsync(operator_, third);
        Assert.Equal(1, (await OkJsonAsync(operator_.PostAsync($"/api/scanning/batches/{batchId}/sort-again"))).GetProperty("placed").GetInt32());
        await WaitProcessedAsync(operator_, third);
        Assert.Equal(2, (await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{third}"))).GetProperty("pageCount").GetInt32());
        var noBarcode = (await OkJsonAsync(operator_.GetAsync($"/api/scanning/batches/{batchId}/answer-pages"))).GetProperty("unmatched").EnumerateArray().Single();
        var pageId = noBarcode.GetProperty("id").GetInt32();
        Assert.Equal("image/png", (await operator_.GetAsync($"/api/scanning/unmatched-pages/{pageId}/image")).Content.Headers.ContentType?.MediaType);
        await RefusedAsync(operator_.PostAsync($"/api/scanning/unmatched-pages/{pageId}/set-aside", new { reason = "" }), System.Net.HttpStatusCode.BadRequest, "set aside");
        await OkJsonAsync(operator_.PostAsync($"/api/scanning/unmatched-pages/{pageId}/set-aside", new { reason = "A practice sheet, not part of any answer book." }));
        Assert.Empty((await OkJsonAsync(operator_.GetAsync($"/api/scanning/batches/{batchId}/answer-pages"))).GetProperty("unmatched").EnumerateArray());

        // Step 2 for one book: its remaining page is added straight to it.
        var added = await UploadFilesAsync(operator_, $"/api/answer-books/{third}/answer-pages", ("book-3-rest.pdf", AnswerBookScan.AnswerPagesPdf(books, [(2, 2), (2, 3)])));
        Assert.Equal(third, added.GetProperty("files")[0].GetProperty("answerBookId").GetInt32());
        await WaitProcessedAsync(operator_, third);
        pages = await OkJsonAsync(operator_.GetAsync($"/api/answer-books/{third}/pages"));
        Assert.Equal(new[] { 2, 3, 4 }, pages.GetProperty("pages").EnumerateArray().Skip(1).Select(x => x.GetProperty("barcodePageNumber").GetInt32()));

        // Whoever uploaded the pile worked on these books, so cannot approve them.
        var checklist = await OkJsonAsync(piles.GetAsync($"/api/answer-books/{ids[1]}/checklist"));
        Assert.True(checklist.GetProperty("isMaker").GetBoolean());
        var history = await OkJsonAsync(Admin.GetAsync("/api/audit-logs?action=AnswerBook.PagesAdded&pageSize=50"));
        Assert.Contains(history.GetProperty("items").EnumerateArray(), a => a.GetProperty("entityId").GetString() == ids[1].ToString());

        // The dashboard shows the three steps in order, with the figures of each for an Exam Admin.
        var steps = (await OkJsonAsync(operator_.GetAsync("/api/dashboard"))).GetProperty("workflow").EnumerateArray().ToList();
        Assert.Equal(["papers", "scanning", "evaluation"], steps.Select(s => s.GetProperty("key").GetString()!));
        Assert.All(steps, s => Assert.Equal(JsonValueKind.Array, s.GetProperty("figures").ValueKind));
        Assert.Contains(steps[1].GetProperty("figures").EnumerateArray(), f => f.GetProperty("label").GetString() == "Answer pages without a book");
        var all = (await OkJsonAsync(Admin.GetAsync("/api/dashboard"))).GetProperty("workflow").EnumerateArray().ToList();
        Assert.All(all, s => Assert.Equal(JsonValueKind.Array, s.GetProperty("figures").ValueKind));
    }
}
