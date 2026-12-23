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
        await Api.CreateUserAsync("list.alpha", ExamAdmin);
        await Api.CreateUserAsync("list.beta", Student);
        var all = await (await Admin.GetAsync("/api/users?search=list.&sortBy=username&descending=true&pageSize=1")).JsonAsync();
        Assert.Equal(2, all.GetProperty("totalCount").GetInt32());
        Assert.Equal("list.beta", Assert.Single(all.GetProperty("items").EnumerateArray()).GetProperty("username").GetString());
        var examAdmins = await (await Admin.GetAsync($"/api/users?search=list.&roleId={ExamAdmin}&status=active")).JsonAsync();
        Assert.Equal("list.alpha", Assert.Single(examAdmins.GetProperty("items").EnumerateArray()).GetProperty("username").GetString());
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

        await Admin.PutAsync($"/api/users/{id}/roles", new { roleIds = new[] { Student } });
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
        Assert.Equal(Forbidden, (await examAdmin.PutAsync($"/api/users/{id}/roles", new { roleIds = new[] { Student } })).StatusCode);
        Assert.Equal(Forbidden, (await examAdmin.PutAsync($"/api/users/{id}/duties", new { duties = new[] { PhysicalControl } })).StatusCode);
    }

    [Fact]
    public async Task Role_changes_are_audited_with_before_and_after()
    {
        var user = await Api.CreateReadyUserAsync("rolechange", ExamAdmin);
        await Admin.PutAsync($"/api/users/{await Api.UserIdAsync("rolechange")}/roles", new { roleIds = new[] { Student } });
        Assert.Equal(Forbidden, (await user.GetAsync("/api/examinations")).StatusCode);
        Assert.Equal(NoContent, (await Admin.PutAsync($"/api/roles/{Student}/permissions", new { permissions = new[] { "Papers.View" } })).StatusCode);
        await Admin.PutAsync($"/api/roles/{Student}/permissions", new { permissions = Array.Empty<string>() });

        async Task<AuditLog> Entry(string action, string about) => await Api.QueryAsync(db => db.AuditLogs.SingleAsync(a => a.Action == action && a.Description.Contains(about)));
        var changed = await Entry(AuditActions.UserRolesChanged, "rolechange");
        Assert.NotNull(changed.ActorUserId);
        Assert.Contains("Exam Admin", changed.Details);
        Assert.Contains("Student", changed.Details);
        Assert.Contains("Papers.View", (await Api.QueryAsync(db => db.AuditLogs.Where(a => a.Action == AuditActions.RolePermissionsChanged && a.Description.Contains("Student"))
            .OrderBy(a => a.Id).FirstAsync())).Details);
    }

    [Fact]
    public async Task Account_manager_cannot_escalate_privileges()
    {
        // No custom roles any more: the Student role is lent account permissions for this test, then given back.
        Assert.Equal(NoContent, (await Admin.PutAsync($"/api/roles/{Student}/permissions",
            new { permissions = new[] { "Users.View", "Users.Edit", "Users.ChangeStatus", "Users.ResetPassword", "Users.AssignRoles", "Roles.View" } })).StatusCode);
        try
        {
            var manager = await Api.CreateReadyUserAsync("escalate", Student);
            await Api.CreateUserAsync("victim", SuperAdmin);
            await Api.CreateUserAsync("plain");
            int victim = await Api.UserIdAsync("victim"), plain = await Api.UserIdAsync("plain"), self = await Api.UserIdAsync("escalate");

            Assert.Equal(Forbidden, (await manager.PutAsync($"/api/users/{plain}/roles", new { roleIds = new[] { SuperAdmin } })).StatusCode);
            Assert.Equal(Forbidden, (await manager.PostAsync($"/api/users/{victim}/reset-password")).StatusCode);
            Assert.Equal(Forbidden, (await manager.PostAsync("/api/users", new { username = "mine", fullName = "M", email = "m@gradex.test", roleIds = new[] { SuperAdmin } })).StatusCode);
            Assert.Equal(UnprocessableEntity, (await manager.PutAsync($"/api/users/{self}/roles", new { roleIds = new[] { Student, ExamAdmin } })).StatusCode);
            Assert.Equal(NoContent, (await manager.PutAsync($"/api/users/{plain}/roles", new { roleIds = new[] { ExamAdmin } })).StatusCode);
        }
        finally
        {
            await Admin.PutAsync($"/api/roles/{Student}/permissions", new { permissions = Array.Empty<string>() });
        }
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
    public async Task Only_super_admin_and_exam_admin_are_staff_roles()
    {
        var options = await (await Admin.GetAsync("/api/roles/options")).JsonAsync();
        Assert.Equal(["Super Admin", "Exam Admin", "Student"], options.EnumerateArray().Select(r => r.GetProperty("name").GetString()!).ToArray());
        Assert.Equal(UnprocessableEntity, (await Admin.PostAsync("/api/roles", new { name = "Examiner", description = "Marks" })).StatusCode);
        Assert.Equal(NotFound, (await Admin.GetAsync("/api/assignments")).StatusCode);
    }

    [Fact]
    public async Task Duties_give_an_exam_admin_their_permissions_and_go_with_the_role()
    {
        var staff = await Api.CreateReadyUserAsync("dutiful", ExamAdmin);
        var id = await Api.UserIdAsync("dutiful");
        Assert.Equal(Forbidden, (await staff.PostAsync("/api/scanning/batches", new { })).StatusCode);
        Assert.Equal(Forbidden, (await staff.GetAsync("/api/marking")).StatusCode);

        var duties = await (await Admin.GetAsync("/api/users/duties")).JsonAsync();
        Assert.Equal(5, duties.GetArrayLength());
        Assert.Equal(NoContent, (await Admin.PutAsync($"/api/users/{id}/duties", new { duties = new[] { Scanning, PhysicalControl } })).StatusCode);
        Assert.Equal(OK, (await staff.GetAsync("/api/marking")).StatusCode);
        Assert.NotEqual(Forbidden, (await staff.PostAsync("/api/scanning/batches", new { })).StatusCode);
        var detail = await (await Admin.GetAsync($"/api/users/{id}")).JsonAsync();
        Assert.Equal(["scanning", "physicalControl"], detail.GetProperty("duties").EnumerateArray().Select(d => d.GetString()!).ToArray());
        var session = await (await staff.RefreshAsync()).JsonAsync();
        Assert.Contains("Evaluations.Mark", session.GetProperty("user").GetProperty("permissions").EnumerateArray().Select(p => p.GetString()));

        // Duties belong to Exam Admins only, and leave with the role.
        await Api.CreateUserAsync("pupil", Student);
        Assert.Equal(UnprocessableEntity, (await Admin.PutAsync($"/api/users/{await Api.UserIdAsync("pupil")}/duties", new { duties = new[] { Papers } })).StatusCode);
        await Admin.PutAsync($"/api/users/{id}/roles", new { roleIds = new[] { Student } });
        Assert.Equal(0, await Api.QueryAsync(db => db.UserDuties.CountAsync(d => d.UserId == id)));
        Assert.Contains("Scanning answer books", (await Api.QueryAsync(db => db.AuditLogs.SingleAsync(a => a.Action == AuditActions.UserDutiesChanged && a.Description.Contains("dutiful")))).Details);
    }

    [Fact]
    public async Task Administrator_resets_password_and_authenticator()
    {
        var user = await Api.CreateReadyUserAsync("helpdesk", ExamAdmin);
        var id = await Api.UserIdAsync("helpdesk");
        var reset = await Admin.PostAsync($"/api/users/{id}/reset-password");
        Assert.Equal(Unauthorized, (await user.GetAsync("/api/auth/me")).StatusCode);
        user.Password = (await reset.JsonAsync()).GetProperty("temporaryPassword").GetString()!;
        await user.PasswordStepAsync("verify");
        Assert.Equal(NoContent, (await Admin.PostAsync($"/api/users/{id}/reset-mfa")).StatusCode);
        await user.EnrollAsync();
    }

    [Fact]
    public async Task System_roles_are_protected()
    {
        var examAdmin = await (await Admin.GetAsync($"/api/roles/{ExamAdmin}")).JsonAsync();
        var rename = new { name = "Marker", isActive = true, rowVersion = examAdmin.GetProperty("rowVersion").GetString() };
        Assert.Equal(UnprocessableEntity, (await Admin.PutAsync($"/api/roles/{ExamAdmin}", rename)).StatusCode);
        Assert.Equal(UnprocessableEntity, (await Admin.PutAsync($"/api/roles/{SuperAdmin}/permissions", new { permissions = Array.Empty<string>() })).StatusCode);
    }

    [Fact]
    public async Task Audit_trail_records_actions_without_secrets_and_cannot_be_altered()
    {
        var password = await Api.CreateUserAsync("audited", ExamAdmin);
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
        var examAdmin = await Api.CreateReadyUserAsync("dash", ExamAdmin);
        var expected = await Api.QueryAsync(db => db.Users.CountAsync());
        var dashboard = await (await Admin.GetAsync("/api/dashboard")).JsonAsync();
        Assert.Equal(expected, dashboard.GetProperty("totalUsers").GetInt32());
        Assert.Equal(JsonValueKind.Number, dashboard.GetProperty("totalCandidates").ValueKind);

        var own = await (await examAdmin.GetAsync("/api/dashboard")).JsonAsync();
        Assert.Equal(JsonValueKind.Null, own.GetProperty("totalUsers").ValueKind);
        Assert.Equal(JsonValueKind.Number, own.GetProperty("approvedBooks").ValueKind);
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
