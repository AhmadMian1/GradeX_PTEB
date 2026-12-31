using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GradeX.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using static System.Net.HttpStatusCode;

namespace GradeX.IntegrationTests;

/// <summary>The Phase 2 acceptance workflow, from uploading the official paper to activating the examination.</summary>
[Collection("api")]
public class PaperWorkflowTests(ApiFixture api) : ApiTest(api)
{
    private ApiUser Admin => Api.Admin;

    private async Task<int> CreateAsync(string url, object body)
    {
        var response = await Admin.PostAsync(url, body);
        Assert.True(response.IsSuccessStatusCode, $"{url}: {await response.Content.ReadAsStringAsync()}");
        return (await response.JsonAsync()).GetProperty("id").GetInt32();
    }
    private async Task<JsonElement> GetAsync(string url, ApiUser? as_ = null)
    {
        var response = await (as_ ?? Admin).GetAsync(url);
        Assert.True(response.IsSuccessStatusCode, $"{url}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }
    private static async Task OkAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }
    private static async Task RejectedAsync(Task<HttpResponseMessage> request, string because, System.Net.HttpStatusCode status = UnprocessableEntity)
    {
        var response = await request;
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(status == response.StatusCode, body);
        Assert.Contains(because, body);
    }
    private async Task<object> VersionOf(string url) => new { rowVersion = (await GetAsync(url)).GetProperty("rowVersion").GetString() };
    private static JsonElement Field(JsonElement upload, string name) => upload.GetProperty("fields").EnumerateArray().Single(f => f.GetProperty("field").GetString() == name);

    [Fact]
    public async Task A_session_technology_and_subject_entered_from_the_paper_are_added_to_the_official_records_on_save()
    {
        var id = (await (await Uploads.UploadAsync(Admin, Uploads.UniqueSample(), "CIT-214 paper A.pdf")).JsonAsync()).GetProperty("id").GetInt32();
        var url = $"/api/paper-uploads/{id}";
        await Uploads.WaitUntilReadAsync(Admin, id);
        async Task Put(params object[] fields) => await OkAsync(Admin.PutAsync($"{url}/fields", new { fields, rowVersion = (await GetAsync(url)).GetProperty("rowVersion").GetString() }));

        await Put(new { field = "centres", value = "All centres", isConfirmed = true }, new { field = "session", value = "2031/32", isConfirmed = true },
            new { field = "technology", value = "Information Technology", isConfirmed = true }, new { field = "subjectCode", value = "cit-214", isConfirmed = true },
            new { field = "subjectName", value = "Computer Applications", isConfirmed = true });
        var form = await GetAsync(url);
        Assert.Equal("2031-2032", Field(form, "session").GetProperty("value").GetString());
        Assert.Contains("New session: 2031-2032", Field(form, "session").GetProperty("note").GetString());
        Assert.Contains("New technology: Information Technology (code IT", Field(form, "technology").GetProperty("note").GetString());
        // Passing marks are not on the paper and never guessed.
        Assert.Contains("CIT-214 is a new subject: enter its passing marks", Field(form, "passingMarks").GetProperty("issue").GetString());
        Assert.False(form.GetProperty("isComplete").GetBoolean());
        await RejectedAsync(Admin.PostAsync($"{url}/verify", await VersionOf(url)), "Passing marks");

        await Put(new { field = "passingMarks", value = "70", isConfirmed = true });
        Assert.Contains("at most 60", Field(await GetAsync(url), "passingMarks").GetProperty("issue").GetString());
        await Put(new { field = "passingMarks", value = "24", isConfirmed = true });
        form = await GetAsync(url);
        Assert.True(form.GetProperty("isComplete").GetBoolean(), form.GetRawText());
        Assert.Contains("New subject: CIT-214 Computer Applications (60 marks, passing 24)", Field(form, "subjectCode").GetProperty("note").GetString());
        Assert.Contains("added to the official records", form.GetProperty("outcome").GetString());

        var verified = await (await Admin.PostAsync($"{url}/verify", await VersionOf(url))).JsonAsync();
        var subject = (await GetAsync("/api/subjects?search=CIT-214")).GetProperty("items").EnumerateArray().Single();
        Assert.Equal(("Computer Applications", 60m, 24m), (subject.GetProperty("name").GetString(), subject.GetProperty("maximumMarks").GetDecimal(), subject.GetProperty("passingMarks").GetDecimal()));
        Assert.Equal("Information Technology", subject.GetProperty("technologies")[0].GetProperty("name").GetString());
        var session = (await GetAsync("/api/sessions?search=2031")).GetProperty("items").EnumerateArray().Single();
        Assert.Equal(("2031-01-01", "2032-12-31"), (session.GetProperty("startDate").GetString(), session.GetProperty("endDate").GetString()));
        var exam = await GetAsync($"/api/examinations/{verified.GetProperty("examinationId").GetInt32()}");
        Assert.Equal("2031-2032", exam.GetProperty("session").GetString());
        var subjectId = subject.GetProperty("id").GetInt32().ToString();
        var actions = await Api.QueryAsync(db => db.AuditLogs.Where(a => a.EntityType == "Subject" && a.EntityId == subjectId).Select(a => a.Action).ToListAsync());
        Assert.Contains(AuditActions.SubjectCreated, actions);
    }

    [Fact]
    public async Task Uploaded_paper_becomes_an_examination_that_is_approved_registered_assigned_and_activated()
    {
        // Official records the paper refers to.
        await CreateAsync("/api/sessions", new { name = "2025-2026", startDate = "2025-09-01", endDate = "2026-08-31" });
        var civil = await CreateAsync("/api/technologies", new { code = "CIT", name = "Civil Technology" });
        await CreateAsync("/api/subjects", new { code = "MATH-113", name = "Applied Mathematics-I", maximumMarks = 100, passingMarks = 40, technologyIds = new[] { civil } });
        var checker = await Api.CreateApproverAsync("flow.checker");
        var head = await Api.CreateApproverAsync("flow.head");
        await Api.CreateStaffAsync("flow.control");

        // 1. Upload the official paper.
        var upload = await Uploads.UploadAsync(Admin, Uploads.UniqueSample(), "MATH-113 paper A.pdf");
        Assert.True(upload.IsSuccessStatusCode, await upload.Content.ReadAsStringAsync());
        var id = (await upload.JsonAsync()).GetProperty("id").GetInt32();
        var url = $"/api/paper-uploads/{id}";

        // 2 and 3. The details are read and fill the form; nothing uncertain is accepted silently.
        var form = await Uploads.WaitUntilReadAsync(Admin, id);
        Assert.Equal("needsReview", form.GetProperty("status").GetString());
        Assert.Equal(2, form.GetProperty("pageCount").GetInt32());
        // The session, technology and subject code are entered by a person, never read from the paper.
        foreach (var name in new[] { "subjectCode", "technology" })
        {
            Assert.Equal(JsonValueKind.Null, Field(form, name).GetProperty("extractedValue").ValueKind);
            Assert.True(Field(form, name).GetProperty("enteredByPerson").GetBoolean());
            Assert.Equal("Enter this from the paper.", Field(form, name).GetProperty("issue").GetString());
        }
        Assert.Equal("2025-2026", Field(form, "session").GetProperty("value").GetString());
        Assert.Equal(JsonValueKind.Null, Field(form, "session").GetProperty("extractedValue").ValueKind);
        Assert.Equal("2026-06-15", Field(form, "examDate").GetProperty("value").GetString());
        Assert.Equal("180", Field(form, "duration").GetProperty("value").GetString());
        Assert.Equal("60", Field(form, "totalMarks").GetProperty("value").GetString());
        Assert.Equal("PBTE Lahore", Field(form, "board").GetProperty("value").GetString());
        Assert.True(Field(form, "centres").GetProperty("needsReview").GetBoolean());
        Assert.False(form.GetProperty("isComplete").GetBoolean());
        Assert.Contains("creates a new examination", form.GetProperty("outcome").GetString());
        await RejectedAsync(Admin.PostAsync($"{url}/verify", await VersionOf(url)), "Technology or trade: Enter this from the paper.");

        var page = await Admin.GetAsync($"{url}/pages/1");
        Assert.Equal("image/png", page.Content.Headers.ContentType?.MediaType);

        // 4. Review, correct and save the examination.
        await OkAsync(Admin.PutAsync($"{url}/fields", new { fields = new[]
        {
            new { field = "centres", value = "All centres", isConfirmed = true }, new { field = "subjectCode", value = "math 113", isConfirmed = true },
            new { field = "technology", value = "Civil Technology", isConfirmed = true }, new { field = "session", value = "2025-2026", isConfirmed = true }
        }, rowVersion = (await GetAsync(url)).GetProperty("rowVersion").GetString() }));
        form = await GetAsync(url);
        Assert.True(form.GetProperty("isComplete").GetBoolean(), form.GetRawText());
        Assert.Equal("MATH-113", Field(form, "subjectCode").GetProperty("value").GetString());
        Assert.All(form.GetProperty("fields").EnumerateArray(), f => Assert.Equal(JsonValueKind.Null, f.GetProperty("note").ValueKind));
        var verified = await (await Admin.PostAsync($"{url}/verify", await VersionOf(url))).JsonAsync();
        int examId = verified.GetProperty("examinationId").GetInt32(), paperId = verified.GetProperty("paperId").GetInt32(), versionId = verified.GetProperty("paperVersionId").GetInt32();
        var exam = await GetAsync($"/api/examinations/{examId}");
        Assert.Equal("DAE First Annual Examination, 2026", exam.GetProperty("name").GetString());
        Assert.Equal("scheduled", exam.GetProperty("status").GetString());
        Assert.True(exam.GetProperty("isRegistrationOpen").GetBoolean());
        await RejectedAsync(Admin.PutAsync($"{url}/fields", new { fields = Array.Empty<object>(), rowVersion = (await GetAsync(url)).GetProperty("rowVersion").GetString() }), "already verified");
        var history = await GetAsync($"{url}/history");
        Assert.Contains(history.GetProperty("changes").EnumerateArray(), c => c.GetProperty("type").GetString() == "edited" && c.GetProperty("field").GetString() == "centres");

        // 5. Register a candidate by roll number from the official list.
        var csv = "RollNumber,RegistrationNumber,CandidateName,FatherName,TechnologyCode,SubjectCodes\n241056,REG-241056,Ayesha Khan,Imran Khan,CIT,MATH-113";
        using (var list = new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "file", "list.csv" } })
            Assert.True((await (await Admin.Http.PostAsync($"/api/examinations/{examId}/official-roll-numbers", list)).JsonAsync()).GetProperty("saved").GetBoolean());
        var lookup = await GetAsync($"/api/examinations/{examId}/roll-numbers/241056");
        Assert.Equal("Ayesha Khan", lookup.GetProperty("candidateName").GetString());
        Assert.Equal(paperId, lookup.GetProperty("subjects")[0].GetProperty("papers")[0].GetProperty("paperId").GetInt32());
        await OkAsync(Admin.PostAsync($"/api/examinations/{examId}/roll-numbers/241056/register", new { }));

        // 6. Read the questions and marks from the original; flagged ones need review before the structure is confirmed.
        var versionUrl = $"/api/paper-versions/{versionId}";
        var extracted = await (await Admin.PostAsync($"{versionUrl}/extract-questions", await VersionOf(versionUrl))).JsonAsync();
        Assert.Equal(20, extracted.GetProperty("questions").GetInt32());
        var version = await GetAsync(versionUrl);

        // 7. The parts and attempt rules were recognized and add up.
        Assert.Empty(version.GetProperty("issues").EnumerateArray());
        Assert.Equal(["Attempt all", "Attempt any 5 out of 7", "Attempt any 2 out of 3"], version.GetProperty("parts").EnumerateArray().Select(p => p.GetProperty("attemptRule").GetString()!));
        Assert.True(version.GetProperty("questionsToReview").GetInt32() > 0);
        await RejectedAsync(Admin.PostAsync($"{versionUrl}/confirm-structure", await VersionOf(versionUrl)), "still needs review");
        await RejectedAsync(Admin.PostAsync($"{versionUrl}/submit", await VersionOf(versionUrl)), "confirm the question structure");
        IEnumerable<JsonElement> All(JsonElement q) => q.GetProperty("children").EnumerateArray().SelectMany(All).Prepend(q);
        foreach (var q in version.GetProperty("parts").EnumerateArray().SelectMany(p => p.GetProperty("questions").EnumerateArray()).SelectMany(All)
            .Where(q => q.GetProperty("reviewReason").ValueKind != JsonValueKind.Null))
            await OkAsync(Admin.PostAsync($"/api/questions/{q.GetProperty("id").GetInt32()}/verify", new { rowVersion = q.GetProperty("rowVersion").GetString() }));
        await OkAsync(Admin.PostAsync($"{versionUrl}/confirm-structure", await VersionOf(versionUrl)));
        await OkAsync(Admin.PostAsync($"{versionUrl}/submit", await VersionOf(versionUrl)));
        await OkAsync(checker.PostAsync($"{versionUrl}/approve", new { rowVersion = (await GetAsync(versionUrl)).GetProperty("rowVersion").GetString(), comment = "Matches the original." }));
        Assert.Contains("Matches the original.", (await GetAsync($"{versionUrl}/history")).GetRawText());

        // 8. Answer key and rubric, written by the admin.
        var key = await CreateAsync($"{versionUrl}/answer-keys", new { });
        foreach (var row in (await GetAsync($"/api/answer-keys/{key}")).GetProperty("rows").EnumerateArray())
            await OkAsync(Admin.PutAsync($"/api/answer-keys/{key}/questions/{row.GetProperty("question").GetProperty("id")}", new
            {
                modelAnswer = "Model answer.", keyPoints = new[] { "concept" }, numericalAnswer = 4, diagramRequirements = "Labelled triangle.", partialMarks = "Half for the method."
            }));
        await OkAsync(Admin.PostAsync($"/api/answer-keys/{key}/submit", await VersionOf($"/api/answer-keys/{key}")));
        var rubric = await CreateAsync($"{versionUrl}/rubrics", new { });
        await OkAsync(Admin.PutAsync($"/api/rubrics/{rubric}/instructions", new { instructions = "Accept any correct method.", rowVersion = (await GetAsync($"/api/rubrics/{rubric}")).GetProperty("rowVersion").GetString() }));
        foreach (var row in (await GetAsync($"/api/rubrics/{rubric}")).GetProperty("rows").EnumerateArray())
        {
            var marks = row.GetProperty("question").GetProperty("maximumMarks").GetDecimal();
            await OkAsync(Admin.PutAsync($"/api/rubrics/{rubric}/questions/{row.GetProperty("question").GetProperty("id")}", new
            {
                points = new[] { new { description = "Correct concept", evidence = "States the definition", marks, allowsPartial = true } },
                zeroMarkConditions = "Blank or unrelated answer.", numericalTolerance = 0
            }));
        }
        await OkAsync(Admin.PostAsync($"/api/rubrics/{rubric}/submit", await VersionOf($"/api/rubrics/{rubric}")));

        // 9. Independent approvers: one Exam Admin approves the key, another the rubric.
        await RejectedAsync(Admin.PostAsync($"/api/rubrics/{rubric}/approve", await VersionOf($"/api/rubrics/{rubric}")), "another person must review");
        await OkAsync(checker.PostAsync($"/api/answer-keys/{key}/approve", await VersionOf($"/api/answer-keys/{key}")));
        await OkAsync(head.PostAsync($"/api/rubrics/{rubric}/approve", await VersionOf($"/api/rubrics/{rubric}")));
        Assert.Equal("Accept any correct method.", (await GetAsync($"/api/papers/{paperId}/evaluation-package")).GetProperty("rubric").GetProperty("instructions").GetString());

        // 10. Someone holds the Physical Examination Control duty; complete the information and activate.
        var readiness = await GetAsync($"/api/examinations/{examId}/readiness");
        Assert.Equal(["information"], readiness.GetProperty("checks").EnumerateArray().Where(c => !c.GetProperty("isMet").GetBoolean()).Select(c => c.GetProperty("key").GetString()!));
        await RejectedAsync(Admin.PutAsync($"/api/examinations/{examId}/status", new { status = "inProgress" }), "cannot be activated");
        var schedule = (await GetAsync($"/api/examinations/{examId}/schedule"))[0];
        await OkAsync(Admin.PutAsync($"/api/papers/{paperId}/schedule", new { examDate = "2026-06-15", startTime = "09:00:00", durationMinutes = 180, rowVersion = schedule.GetProperty("rowVersion").GetString() }));
        Assert.True((await GetAsync($"/api/examinations/{examId}/readiness")).GetProperty("canActivate").GetBoolean());
        await OkAsync(Admin.PutAsync($"/api/examinations/{examId}/status", new { status = "inProgress" }));
        exam = await GetAsync($"/api/examinations/{examId}");
        Assert.Equal("inProgress", exam.GetProperty("status").GetString());
        Assert.False(exam.GetProperty("isRegistrationOpen").GetBoolean());
        Assert.True((await GetAsync("/api/examinations/overview")).GetProperty("active").GetInt32() >= 1);
    }

    [Fact]
    public async Task Uploads_are_checked_stored_privately_and_audited()
    {
        await RejectedAsync(Uploads.UploadAsync(Admin, Encoding.UTF8.GetBytes("not a paper at all"), "paper.pdf"), "Upload a PDF, JPG or PNG");
        await RejectedAsync(Uploads.UploadAsync(Admin, [.. "%PDF-1.4 broken"u8], "paper.pdf"), "damaged");
        var sample = Uploads.UniqueSample();
        var first = await Uploads.UploadAsync(Admin, sample, @"C:\fakepath\..\paper.pdf");
        Assert.True(first.IsSuccessStatusCode, await first.Content.ReadAsStringAsync());
        var id = (await first.JsonAsync()).GetProperty("id").GetInt32();
        await RejectedAsync(Uploads.UploadAsync(Admin, sample, "again.pdf"), "already been uploaded", Conflict);

        var upload = await Uploads.WaitUntilReadAsync(Admin, id);
        Assert.Equal("paper.pdf", upload.GetProperty("fileName").GetString());
        // The stored file is encrypted: the original bytes do not appear anywhere in storage.
        var stored = Directory.GetFiles(Api.StoragePath, "*.bin", SearchOption.AllDirectories).Select(File.ReadAllBytes);
        Assert.DoesNotContain(stored, bytes => bytes.AsSpan().IndexOf("PUNJAB BOARD"u8) >= 0 || bytes.AsSpan().StartsWith("%PDF"u8));
        var original = await Admin.GetAsync($"/api/paper-uploads/{id}/original");
        Assert.Equal(sample, await original.Content.ReadAsByteArrayAsync());
        Assert.Contains("PaperUpload.OriginalOpened", await (await Admin.GetAsync("/api/audit-logs?action=PaperUpload.OriginalOpened")).Content.ReadAsStringAsync());
        Assert.Equal(NotFound, (await Admin.GetAsync($"/api/paper-uploads/{id}/pages/9")).StatusCode);

        // Staff only: a student may not upload and cannot even see the uploads.
        var other = await Api.CreateReadyUserAsync("upload.other", Student);
        Assert.Equal(Forbidden, (await other.GetAsync($"/api/paper-uploads/{id}")).StatusCode);
        Assert.Equal(Forbidden, (await Uploads.UploadAsync(other, Uploads.UniqueSample())).StatusCode);

        await OkAsync(Admin.PostAsync($"/api/paper-uploads/{id}/discard"));
        Assert.Equal(NotFound, (await Admin.GetAsync($"/api/paper-uploads/{id}/original")).StatusCode);
        Assert.Contains("cannot be changed or deleted", (await Assert.ThrowsAnyAsync<Exception>(() =>
            Api.QueryAsync(db => Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlRawAsync(db.Database, "DELETE PaperFieldChanges WHERE PaperUploadId = {0}", id)))).Message);
    }
}
