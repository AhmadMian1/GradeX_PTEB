using GradeX.Domain.Auditing;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using static System.Net.HttpStatusCode;

namespace GradeX.IntegrationTests;

[Collection("api")]
public class AdministrationTests(ApiFixture api) : ApiTest(api)
{
    private ApiUser Admin => Api.Admin;

    [Fact]
    public async Task Endpoints_enforce_permissions()
    {
        var anonymous = Api.NewBrowser();
        var student = await Api.CreateReadyUserAsync("student1", Student);
        foreach (var url in new[] { "/api/users", "/api/users/1", "/api/users/1/activity", "/api/roles", "/api/roles/options", "/api/permissions", "/api/dashboard", "/api/audit-logs" })
        {
            Assert.Equal(Unauthorized, (await anonymous.GetAsync(url)).StatusCode);
            Assert.Equal(Forbidden, (await student.GetAsync(url)).StatusCode);
            Assert.Equal(OK, (await Admin.GetAsync(url)).StatusCode);
        }
        Assert.Equal(Forbidden, (await student.PostAsync("/api/users")).StatusCode);
    }

    [Fact]
    public async Task User_list_filters_sorts_and_pages()
    {
        await Api.CreateUserAsync("list.alpha", Examiner);
        await Api.CreateUserAsync("list.beta", Student);
        var all = await (await Admin.GetAsync("/api/users?search=list.&sortBy=username&descending=true&pageSize=1")).JsonAsync();
        Assert.Equal(2, all.GetProperty("totalCount").GetInt32());
        Assert.Equal("list.beta", Assert.Single(all.GetProperty("items").EnumerateArray()).GetProperty("username").GetString());
        var examiners = await (await Admin.GetAsync($"/api/users?search=list.&roleId={Examiner}&status=active")).JsonAsync();
        Assert.Equal("list.alpha", Assert.Single(examiners.GetProperty("items").EnumerateArray()).GetProperty("username").GetString());
        Assert.Equal(BadRequest, (await Admin.GetAsync("/api/users?pageSize=5000")).StatusCode);
    }

    [Fact]
    public async Task Invalid_and_duplicate_users_are_rejected()
    {
        var invalid = await Admin.PostAsync("/api/users", new { username = "a b", fullName = "", email = "nope", phoneNumber = "abc", roleIds = Array.Empty<int>() });
        Assert.Equal(BadRequest, invalid.StatusCode);
        var errors = (await invalid.JsonAsync()).GetProperty("errors");
        foreach (var field in new[] { "username", "fullName", "email", "phoneNumber" }) Assert.True(errors.TryGetProperty(field, out _), field);

        await Api.CreateUserAsync("dup");
        Assert.Equal(Conflict, (await Admin.PostAsync("/api/users", new { username = "DUP", fullName = "D", email = "other@gradex.test", roleIds = Array.Empty<int>() })).StatusCode);
    }

    [Fact]
    public async Task Stale_edits_are_rejected()
    {
        await Api.CreateUserAsync("stale");
        var id = await Api.UserIdAsync("stale");
        var rowVersion = (await (await Admin.GetAsync($"/api/users/{id}")).JsonAsync()).GetProperty("rowVersion").GetString();
        Assert.Equal(NoContent, (await Admin.PutAsync($"/api/users/{id}", new { fullName = "First", email = "stale@gradex.test", rowVersion })).StatusCode);
        Assert.Equal(Conflict, (await Admin.PutAsync($"/api/users/{id}", new { fullName = "Second", email = "stale@gradex.test", rowVersion })).StatusCode);
    }

    [Fact]
    public async Task Deactivation_and_role_changes_apply_to_the_next_request()
    {
        var user = await Api.CreateReadyUserAsync("instant", ExamAdmin);
        var id = await Api.UserIdAsync("instant");
        Assert.Equal(OK, (await user.GetAsync("/api/examinations")).StatusCode);

        await Admin.PutAsync($"/api/users/{id}/roles", new { roleIds = new[] { Examiner } });
        Assert.Equal(Forbidden, (await user.GetAsync("/api/examinations")).StatusCode);
        await Admin.PutAsync($"/api/users/{id}/status", new { isActive = false });
        Assert.Equal(Unauthorized, (await user.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(Unauthorized, (await user.LoginAsync()).StatusCode);
    }

    [Fact]
    public async Task Exam_admin_manages_examinations_but_not_accounts()
    {
        var examAdmin = await Api.CreateReadyUserAsync("separate", ExamAdmin);
        var id = await Api.UserIdAsync("separate");
        Assert.Equal(OK, (await examAdmin.GetAsync("/api/examinations")).StatusCode);
        foreach (var url in new[] { "/api/users", "/api/roles", "/api/audit-logs" }) Assert.Equal(Forbidden, (await examAdmin.GetAsync(url)).StatusCode);
        Assert.Equal(Forbidden, (await examAdmin.PostAsync($"/api/users/{id}/reset-password")).StatusCode);
        Assert.Equal(Forbidden, (await examAdmin.PutAsync($"/api/users/{id}/roles", new { roleIds = new[] { Examiner } })).StatusCode);
    }

    [Fact]
    public async Task Role_changes_are_audited_with_before_and_after()
    {
        var user = await Api.CreateReadyUserAsync("rolechange", ExamAdmin);
        await Admin.PutAsync($"/api/users/{await Api.UserIdAsync("rolechange")}/roles", new { roleIds = new[] { Examiner } });
        Assert.Equal(Forbidden, (await user.GetAsync("/api/examinations")).StatusCode);
        var role = (await (await Admin.PostAsync("/api/roles", new { name = "Audited role", description = "For the audit log" })).JsonAsync()).GetProperty("id").GetInt32();
        await Admin.PutAsync($"/api/roles/{role}/permissions", new { permissions = new[] { "Papers.View" } });

        async Task<AuditLog> Entry(string action, string about) => await Api.QueryAsync(db => db.AuditLogs.SingleAsync(a => a.Action == action && a.Description.Contains(about)));
        var changed = await Entry(AuditActions.UserRolesChanged, "rolechange");
        Assert.NotNull(changed.ActorUserId);
        Assert.Contains("Exam Admin", changed.Details);
        Assert.Contains("Examiner", changed.Details);
        Assert.Contains("Papers.View", (await Entry(AuditActions.RolePermissionsChanged, "Audited role")).Details);
    }

    [Fact]
    public async Task Account_manager_cannot_escalate_privileges()
    {
        var role = (await (await Admin.PostAsync("/api/roles", new { name = "Account manager", description = "Looks after accounts" })).JsonAsync()).GetProperty("id").GetInt32();
        await Admin.PutAsync($"/api/roles/{role}/permissions", new { permissions = new[] { "Users.View", "Users.Edit", "Users.ChangeStatus", "Users.ResetPassword", "Users.AssignRoles", "Roles.View" } });
        var manager = await Api.CreateReadyUserAsync("escalate", role);
        await Api.CreateUserAsync("victim", SuperAdmin);
        await Api.CreateUserAsync("plain");
        int victim = await Api.UserIdAsync("victim"), plain = await Api.UserIdAsync("plain"), self = await Api.UserIdAsync("escalate");

        Assert.Equal(Forbidden, (await manager.PutAsync($"/api/users/{plain}/roles", new { roleIds = new[] { SuperAdmin } })).StatusCode);
        Assert.Equal(Forbidden, (await manager.PostAsync($"/api/users/{victim}/reset-password")).StatusCode);
        Assert.Equal(Forbidden, (await manager.PostAsync("/api/users", new { username = "mine", fullName = "M", email = "m@gradex.test", roleIds = new[] { SuperAdmin } })).StatusCode);
        Assert.Equal(UnprocessableEntity, (await manager.PutAsync($"/api/users/{self}/roles", new { roleIds = new[] { role, Examiner } })).StatusCode);
        Assert.Equal(NoContent, (await manager.PutAsync($"/api/users/{plain}/roles", new { roleIds = new[] { Examiner } })).StatusCode);
    }

    [Fact]
    public async Task Only_super_admin_can_create_users()
    {
        object NewUser(string name) => new { username = name, fullName = "New", email = $"{name}@gradex.test", roleIds = Array.Empty<int>() };
        var examAdmin = await Api.CreateReadyUserAsync("nocreate", ExamAdmin);
        Assert.Equal(Forbidden, (await examAdmin.PostAsync("/api/users", NewUser("byexamadmin"))).StatusCode);
        Assert.Equal(Created, (await Admin.PostAsync("/api/users", NewUser("bysuperadmin"))).StatusCode);

        // The permission cannot be handed to another role, through the API or directly in the database.
        var grant = await Admin.PutAsync($"/api/roles/{ExamAdmin}/permissions", new { permissions = new[] { "Users.View", "Users.Create" } });
        Assert.Equal(UnprocessableEntity, grant.StatusCode);
        var error = await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db =>
            db.Database.ExecuteSqlRawAsync("INSERT INTO RolePermissions (RoleId, PermissionId) VALUES (2, 3)")));
        Assert.Contains("CK_RolePermissions_SuperAdminOnly", error.Message);
    }

    [Fact]
    public async Task Only_super_admin_can_assign_examiners()
    {
        var examAdmin = await Api.CreateReadyUserAsync("noassign", ExamAdmin);
        Assert.Equal(OK, (await examAdmin.GetAsync("/api/assignments")).StatusCode);
        Assert.Equal(Forbidden, (await examAdmin.PostAsync("/api/assignments", new { examinerId = 1, paperId = 1, workload = 5 })).StatusCode);
        Assert.Equal(Forbidden, (await examAdmin.PostAsync("/api/assignments/1/books", new { })).StatusCode);
        Assert.Equal(Forbidden, (await examAdmin.PutAsync("/api/assignments/1/status", new { status = "cancelled" })).StatusCode);

        var grant = await Admin.PutAsync($"/api/roles/{ExamAdmin}/permissions", new { permissions = new[] { "Assignments.View", "Assignments.Manage" } });
        Assert.Equal(UnprocessableEntity, grant.StatusCode);
        var error = await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db =>
            db.Database.ExecuteSqlRawAsync("INSERT INTO RolePermissions (RoleId, PermissionId) VALUES (2, 30)")));
        Assert.Contains("CK_RolePermissions_SuperAdminOnly", error.Message);
    }

    [Fact]
    public async Task Administrator_resets_password_and_authenticator()
    {
        var user = await Api.CreateReadyUserAsync("helpdesk", Examiner);
        var id = await Api.UserIdAsync("helpdesk");
        var reset = await Admin.PostAsync($"/api/users/{id}/reset-password");
        Assert.Equal(Unauthorized, (await user.GetAsync("/api/auth/me")).StatusCode);
        user.Password = (await reset.JsonAsync()).GetProperty("temporaryPassword").GetString()!;
        await user.PasswordStepAsync("verify");
        Assert.Equal(NoContent, (await Admin.PostAsync($"/api/users/{id}/reset-mfa")).StatusCode);
        await user.EnrollAsync();
    }

    [Fact]
    public async Task System_roles_are_protected_and_custom_roles_work()
    {
        var examiner = await (await Admin.GetAsync($"/api/roles/{Examiner}")).JsonAsync();
        var rename = new { name = "Marker", isActive = true, rowVersion = examiner.GetProperty("rowVersion").GetString() };
        Assert.Equal(UnprocessableEntity, (await Admin.PutAsync($"/api/roles/{Examiner}", rename)).StatusCode);
        Assert.Equal(UnprocessableEntity, (await Admin.PutAsync($"/api/roles/{SuperAdmin}/permissions", new { permissions = Array.Empty<string>() })).StatusCode);

        var created = await Admin.PostAsync("/api/roles", new { name = "Auditor", description = "Reads the trail" });
        Assert.Equal(Created, created.StatusCode);
        var id = (await created.JsonAsync()).GetProperty("id").GetInt32();
        Assert.True(id >= 1000);
        Assert.Equal(NoContent, (await Admin.PutAsync($"/api/roles/{id}/permissions", new { permissions = new[] { "AuditLogs.View" } })).StatusCode);
        var auditor = await Api.CreateReadyUserAsync("auditor", id);
        Assert.Equal(OK, (await auditor.GetAsync("/api/audit-logs")).StatusCode);
        Assert.Equal(Forbidden, (await auditor.GetAsync("/api/users")).StatusCode);
    }

    [Fact]
    public async Task Audit_trail_records_actions_without_secrets_and_cannot_be_altered()
    {
        var password = await Api.CreateUserAsync("audited", Examiner);
        var id = await Api.UserIdAsync("audited");
        var activity = await (await Admin.GetAsync($"/api/users/{id}/activity")).JsonAsync();
        var entry = Assert.Single(activity.GetProperty("items").EnumerateArray());
        Assert.Equal("User.Created", entry.GetProperty("action").GetString());
        Assert.Equal("superadmin", entry.GetProperty("actorName").GetString());
        Assert.DoesNotContain(password, entry.GetRawText());

        var count = await Api.QueryAsync(db => db.AuditLogs.CountAsync());
        foreach (var sql in new[] { "DELETE FROM AuditLogs", "UPDATE AuditLogs SET Succeeded = 1" })
        {
            var error = await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db => db.Database.ExecuteSqlRawAsync(sql)));
            Assert.Contains("cannot be changed or deleted", error.Message);
        }
        Assert.Equal(count, await Api.QueryAsync(db => db.AuditLogs.CountAsync()));
    }

    [Fact]
    public async Task Audit_log_filters()
    {
        await Api.NewBrowser("ghost.user").LoginAsync();
        var result = await (await Admin.GetAsync("/api/audit-logs?action=Auth.LoginFailed&succeeded=false&search=ghost")).JsonAsync();
        Assert.Equal("ghost.user", Assert.Single(result.GetProperty("items").EnumerateArray()).GetProperty("actorName").GetString());
        var tomorrow = Uri.EscapeDataString(Api.Clock.GetUtcNow().AddDays(1).ToString("O"));
        Assert.Equal(0, (await (await Admin.GetAsync($"/api/audit-logs?from={tomorrow}")).JsonAsync()).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Dashboard_reports_real_counts_and_null_for_data_the_caller_may_not_see()
    {
        var examiner = await Api.CreateReadyUserAsync("dash", Examiner);
        var expected = await Api.QueryAsync(db => db.Users.CountAsync());
        var dashboard = await (await Admin.GetAsync("/api/dashboard")).JsonAsync();
        Assert.Equal(expected, dashboard.GetProperty("totalUsers").GetInt32());
        Assert.Equal(JsonValueKind.Number, dashboard.GetProperty("totalCandidates").ValueKind);

        var own = await (await examiner.GetAsync("/api/dashboard")).JsonAsync();
        Assert.Equal(JsonValueKind.Null, own.GetProperty("totalUsers").ValueKind);
        Assert.Equal(JsonValueKind.Null, own.GetProperty("totalCandidates").ValueKind);
        Assert.All(own.GetProperty("recentActivities").EnumerateArray(), a => Assert.Equal("dash", a.GetProperty("actorName").GetString()));
    }

    [Fact]
    public async Task Swagger_document_and_health_check_are_served()
    {
        var swaggerResponse = await Api.NewBrowser().GetAsync("/swagger/v1/swagger.json");
        Assert.True(swaggerResponse.IsSuccessStatusCode, await swaggerResponse.Content.ReadAsStringAsync());
        var swagger = await swaggerResponse.JsonAsync();
        Assert.True(swagger.GetProperty("paths").TryGetProperty("/api/auth/login", out _));
        Assert.Equal(OK, (await Api.NewBrowser().GetAsync("/health")).StatusCode);
    }
}
