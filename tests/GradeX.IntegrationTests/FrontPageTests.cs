using System.Text.Json;
using GradeX.Domain.Auditing;
using GradeX.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using static System.Net.HttpStatusCode;

namespace GradeX.IntegrationTests;

/// <summary>Per-Exam-Admin permissions, deleting unused accounts, and front-page scanning (user decisions, 2026-12-30).</summary>
[Collection("api")]
public class FrontPageTests(ApiFixture api) : ApiTest(api)
{
    private ApiUser Admin => Api.Admin;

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

    private static Task<HttpResponseMessage> Upload(ApiUser user, byte[] content, string name = "front.jpg")
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(content), "file", name } };
        return user.Http.PostAsync("/api/front-pages", form);
    }

    private static async Task<List<string>> PermissionsOf(ApiUser user) =>
        [.. (await (await user.RefreshAsync()).JsonAsync()).GetProperty("user").GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!)];

    private static JsonElement Field(JsonElement scan, string field) => scan.GetProperty("fields").EnumerateArray().Single(f => f.GetProperty("field").GetString() == field);

    /// <summary>What a person sends on Confirm and save: the values shown, with some corrected, and every unclear one ticked.</summary>
    private static object SaveBody(JsonElement scan, Dictionary<string, string?> corrections, bool sameRollAndSubject = false) => new
    {
        fields = scan.GetProperty("fields").EnumerateArray().Select(f =>
        {
            var name = f.GetProperty("field").GetString()!;
            return new { field = name, value = corrections.TryGetValue(name, out var v) ? v : f.GetProperty("value").GetString(), @checked = true };
        }),
        sameRollAndSubjectAccepted = sameRollAndSubject,
        rowVersion = scan.GetProperty("rowVersion").GetString()
    };

    private static Dictionary<string, string?> Clean(string serial, string roll = "241056", string subject = "MATH-113") => new()
    {
        ["barcode"] = serial, ["serialNumber"] = serial, ["rollNumber"] = roll, ["rollNumberInWords"] = null, ["examDate"] = "15/06/2026",
        ["paperType"] = "A", ["subjectCode"] = subject, ["candidateSignature"] = "Present", ["superintendentSignature"] = "Present"
    };

    [Fact]
    public async Task A_new_exam_admin_starts_with_front_pages_and_the_super_admin_chooses_more()
    {
        var examAdmin = await Api.CreateNewExamAdminAsync("perm.new");
        var id = await Api.UserIdAsync("perm.new");
        Assert.Equal(["Checking.Mark", "Checking.Upload", "Checking.View", "Dashboard.View", "FrontPages.Scan", "FrontPages.View"], (await PermissionsOf(examAdmin)).Order());
        Assert.Equal(Forbidden, (await examAdmin.GetAsync("/api/examinations")).StatusCode);
        Assert.Equal(OK, (await examAdmin.GetAsync("/api/front-pages")).StatusCode);
        Assert.Equal(OK, (await examAdmin.GetAsync("/api/dashboard")).StatusCode);

        // The choices are the Exam Admin role's permissions; approvals and account management are never among them.
        var choices = await OkJsonAsync(Admin.GetAsync($"/api/users/{id}/permissions"));
        Assert.True(choices.GetProperty("applies").GetBoolean());
        var codes = choices.GetProperty("choices").EnumerateArray().Select(c => c.GetProperty("code").GetString()!).ToList();
        Assert.Contains("Scanning.Manage", codes);
        Assert.DoesNotContain(codes, c => c.EndsWith(".Approve") || c.StartsWith("Users.") || c.StartsWith("Roles."));
        Assert.True(choices.GetProperty("choices").EnumerateArray().Single(c => c.GetProperty("code").GetString() == "Dashboard.View").GetProperty("alwaysOn").GetBoolean());

        await RefusedAsync(Admin.PutAsync($"/api/users/{id}/permissions", new { codes = new[] { "FrontPages.View", "Papers.Approve" } }), UnprocessableEntity, "cannot be given to an Exam Admin");
        Assert.Equal(NoContent, (await Admin.PutAsync($"/api/users/{id}/permissions", new { codes = new[] { "FrontPages.View", "Examinations.View" } })).StatusCode);
        // Takes effect at once, without signing in again.
        Assert.Equal(OK, (await examAdmin.GetAsync("/api/examinations")).StatusCode);
        Assert.Equal(Forbidden, (await Upload(examAdmin, [1, 2, 3])).StatusCode);
        Assert.Equal(["Dashboard.View", "Examinations.View", "FrontPages.View"], (await PermissionsOf(examAdmin)).Order());

        // An Exam Admin can never choose permissions or delete accounts, not even their own.
        Assert.Equal(Forbidden, (await examAdmin.PutAsync($"/api/users/{id}/permissions", new { codes = codes })).StatusCode);
        Assert.Equal(Forbidden, (await examAdmin.Http.DeleteAsync($"/api/users/{id}")).StatusCode);
        // The database refuses an approval given behind the application's back.
        Assert.Contains("CK_UserPermissions_NeverSuperAdminOnly", (await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db =>
            db.Database.ExecuteSqlAsync($"INSERT INTO UserPermissions (UserId, PermissionId, GrantedAt) VALUES ({id}, 42, SYSUTCDATETIME())")))).Message);
        // A Super Admin holds everything; there is nothing to choose.
        var superAdmin = await OkJsonAsync(Admin.GetAsync("/api/users/1/permissions"));
        Assert.False(superAdmin.GetProperty("applies").GetBoolean());
        Assert.True(await Api.QueryAsync(db => db.AuditLogs.AnyAsync(a => a.Action == AuditActions.UserPermissionsChanged && a.TargetUserId == id)));
    }

    [Fact]
    public async Task Unused_accounts_are_deleted_and_accounts_with_work_can_only_be_deactivated()
    {
        await Api.CreateUserAsync("del.unused", ExamAdmin);
        var unused = await Api.UserIdAsync("del.unused");
        Assert.Equal(NoContent, (await Admin.Http.DeleteAsync($"/api/users/{unused}")).StatusCode);
        Assert.Equal(NotFound, (await Admin.GetAsync($"/api/users/{unused}")).StatusCode);
        Assert.Equal(0, (await OkJsonAsync(Admin.GetAsync("/api/users?search=del.unused"))).GetProperty("totalCount").GetInt32());
        // The name is free again; the old account can never sign in.
        await Api.CreateUserAsync("del.unused", ExamAdmin);
        Assert.True(await Api.QueryAsync(db => db.AuditLogs.AnyAsync(a => a.Action == AuditActions.UserDeleted && a.TargetUserId == unused)));
        Assert.True(await Api.QueryAsync(db => db.Users.AnyAsync(u => u.Id == unused && !u.IsActive && u.DeletedAt != null)));

        var worker = await Api.CreateNewExamAdminAsync("del.worker");
        await OkJsonAsync(Upload(worker, AnswerBookScan.CoverJpeg(new AnswerBookContent(Barcode: "880000101"))));
        var workerId = await Api.UserIdAsync("del.worker");
        await RefusedAsync(Admin.Http.DeleteAsync($"/api/users/{workerId}"), UnprocessableEntity, "can only be deactivated");
        Assert.Equal(NoContent, (await Admin.PutAsync($"/api/users/{workerId}/status", new { isActive = false })).StatusCode);

        await RefusedAsync(Admin.Http.DeleteAsync("/api/users/1"), UnprocessableEntity, "cannot delete your own account");
        await Api.CreateApproverAsync("del.super");
        await RefusedAsync(Admin.Http.DeleteAsync($"/api/users/{await Api.UserIdAsync("del.super")}"), UnprocessableEntity, "Super Admin account cannot be deleted");
    }

    [Fact]
    public async Task A_front_page_is_read_corrected_confirmed_and_saved_once()
    {
        var examAdmin = await Api.CreateNewExamAdminAsync("fp.scanner");
        var student = await Api.CreateReadyUserAsync("fp.student", Student);
        Assert.Equal(Forbidden, (await student.GetAsync("/api/front-pages")).StatusCode);

        var image = AnswerBookScan.CoverJpeg(new AnswerBookContent(Barcode: "770000111"));
        var scan = await OkJsonAsync(Upload(examAdmin, image));
        var id = scan.GetProperty("id").GetInt32();
        Assert.Equal("review", scan.GetProperty("status").GetString());
        Assert.StartsWith("FP-", scan.GetProperty("number").GetString());
        Assert.True(scan.GetProperty("canChange").GetBoolean());
        Assert.Equal("770000111", Field(scan, "barcode").GetProperty("extractedValue").GetString());
        Assert.Equal("241056", Field(scan, "rollNumber").GetProperty("extractedValue").GetString());
        // The name is not on the PBTE front page, so nothing is filled in.
        Assert.Equal("missing", Field(scan, "candidateName").GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, Field(scan, "candidateName").GetProperty("value").ValueKind);

        var original = await examAdmin.Http.GetAsync($"/api/front-pages/{id}/image");
        Assert.Equal("image/jpeg", original.Content.Headers.ContentType?.MediaType);
        Assert.Equal(image, await original.Content.ReadAsByteArrayAsync());
        await RefusedAsync(Upload(examAdmin, image), Conflict, "already open for review");
        await RefusedAsync(Upload(examAdmin, AnswerBookScan.FirstPagesPdf(new AnswerBookContent()), "front.pdf"), UnprocessableEntity, "JPG, JPEG or PNG");

        // Checks before saving, shown beside each detail.
        var wrong = Clean("770000111");
        (wrong["rollNumber"], wrong["serialNumber"], wrong["paperType"], wrong["examDate"]) = ("24AB", "770000112", "C", "31/02/2026");
        var invalid = await examAdmin.PostAsync($"/api/front-pages/{id}/save", SaveBody(scan, wrong));
        Assert.Equal(BadRequest, invalid.StatusCode);
        var errors = (await invalid.JsonAsync()).GetProperty("errors");
        foreach (var key in new[] { "rollNumber", "serialNumber", "paperType", "examDate" }) Assert.True(errors.TryGetProperty(key, out _), key);

        var saved = await OkJsonAsync(examAdmin.PostAsync($"/api/front-pages/{id}/save", SaveBody(scan, Clean("770000111"))));
        Assert.Equal("saved", saved.GetProperty("status").GetString());
        Assert.False(saved.GetProperty("canChange").GetBoolean());
        Assert.Equal("2026-06-15", Field(saved, "examDate").GetProperty("value").GetString());
        await RefusedAsync(examAdmin.PostAsync($"/api/front-pages/{id}/save", SaveBody(saved, Clean("770000111"))), UnprocessableEntity, "can no longer be changed");
        await RefusedAsync(Upload(examAdmin, image), Conflict, "already saved");

        // The same answer book cannot be saved twice, even from another scan of it.
        var again = await OkJsonAsync(Upload(examAdmin, AnswerBookScan.CoverJpeg(new AnswerBookContent(Barcode: "770000111", ExamDate: "16-06-2026"))));
        await RefusedAsync(examAdmin.PostAsync($"/api/front-pages/{again.GetProperty("id").GetInt32()}/save", SaveBody(again, Clean("770000111"))), Conflict, "already saved");
        Assert.Equal(NoContent, (await examAdmin.PostAsync($"/api/front-pages/{again.GetProperty("id").GetInt32()}/cancel",
            new { reason = "Scanned twice.", rowVersion = again.GetProperty("rowVersion").GetString() })).StatusCode);

        // Same roll number and subject on another book: saved only when the person says it is another examination.
        var other = await OkJsonAsync(Upload(examAdmin, AnswerBookScan.CoverJpeg(new AnswerBookContent(Barcode: "770000222"))));
        var otherId = other.GetProperty("id").GetInt32();
        await RefusedAsync(examAdmin.PostAsync($"/api/front-pages/{otherId}/save", SaveBody(other, Clean("770000222"))), Conflict, "Different examination");
        Assert.True((await OkJsonAsync(examAdmin.PostAsync($"/api/front-pages/{otherId}/save", SaveBody(other, Clean("770000222"), true))))
            .GetProperty("sameRollAndSubjectAccepted").GetBoolean());

        var list = await OkJsonAsync(examAdmin.GetAsync("/api/front-pages?search=770000&status=saved"));
        Assert.Equal(2, list.GetProperty("totalCount").GetInt32());
        Assert.True((await OkJsonAsync(examAdmin.GetAsync("/api/front-pages/summary"))).GetProperty("saved").GetInt32() >= 2);

        // Saved details are locked in the database too.
        foreach (var sql in new[] { $"UPDATE FrontPageScans SET RollNumber = '1' WHERE Id = {id}", $"UPDATE FrontPageFieldValues SET Value = '1' WHERE FrontPageScanId = {id}", $"DELETE FrontPageScans WHERE Id = {id}" })
            Assert.Contains("cannot be changed", (await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db => db.Database.ExecuteSqlRawAsync(sql)))).Message);
        var actions = await Api.QueryAsync(db => db.AuditLogs.Where(a => a.EntityType == "FrontPageScan" && a.EntityId == id.ToString()).Select(a => a.Action).ToListAsync());
        Assert.Equal([AuditActions.FrontPageUploaded, AuditActions.FrontPageSaved], actions);
    }
}
