using System.Net;
using Microsoft.EntityFrameworkCore;
using static System.Net.HttpStatusCode;

namespace GradeX.IntegrationTests;

[Collection("api")]
public class AuthenticationTests(ApiFixture api) : ApiTest(api)
{
    [Fact]
    public async Task Password_alone_gives_no_access()
    {
        var user = await Api.CreateReadyUserAsync("mfaonly", ExamAdmin);
        var browser = Api.NewBrowser(user.Username, user.Password);
        var mfaToken = await browser.PasswordStepAsync("verify");
        browser.Http.DefaultRequestHeaders.Authorization = new("Bearer", mfaToken);
        Assert.Equal(Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Refresh_token_is_only_in_a_hardened_cookie()
    {
        var user = await Api.CreateReadyUserAsync("cookie", ExamAdmin);
        var response = await user.RefreshAsync();
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        foreach (var flag in new[] { "httponly", "secure", "samesite=strict", "path=/api/auth" }) Assert.Contains(flag, cookie);
        Assert.DoesNotContain("refreshToken", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Temporary_password_must_be_changed_before_anything_else()
    {
        var user = Api.NewBrowser("temp", await Api.CreateUserAsync("temp", ExamAdmin));
        await user.EnrollAsync();
        Assert.Equal(Forbidden, (await user.GetAsync("/api/examinations")).StatusCode);
        await user.PostAsync("/api/auth/change-password", new { currentPassword = user.Password, newPassword = "Chosen#Temp123" });
        Assert.Equal(OK, (await user.GetAsync("/api/examinations")).StatusCode);
    }

    [Fact]
    public async Task Account_locks_after_five_failures_and_recovers_after_the_lockout_period()
    {
        var user = await Api.CreateReadyUserAsync("locked", ExamAdmin);
        for (var i = 0; i < 5; i++) Assert.Equal(Unauthorized, (await user.LoginAsync("Wrong#Password1")).StatusCode);
        Assert.Equal(Unauthorized, (await user.LoginAsync()).StatusCode);
        Assert.True(await Api.QueryAsync(db => db.AuditLogs.AnyAsync(a => a.Action == "Auth.AccountLocked" && a.ActorName == "locked")));

        Api.Clock.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal(OK, (await user.LoginAsync()).StatusCode);
    }

    [Fact]
    public async Task Parallel_guesses_are_all_counted()
    {
        var user = await Api.CreateReadyUserAsync("parallel", ExamAdmin);
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => user.LoginAsync("Wrong#Password1")));
        Assert.Equal(Unauthorized, (await user.LoginAsync()).StatusCode);
    }

    [Fact]
    public async Task Wrong_authenticator_codes_also_lock_the_account()
    {
        var user = await Api.CreateReadyUserAsync("totplock", ExamAdmin);
        var mfaToken = await user.PasswordStepAsync("verify");
        for (var i = 0; i < 5; i++)
        {
            var wrong = user.NextCode() == "000000" ? "111111" : "000000";
            Assert.Equal(UnprocessableEntity, (await user.PostAsync("/api/auth/mfa/verify", new { mfaToken, code = wrong })).StatusCode);
        }
        Assert.Equal(UnprocessableEntity, (await user.PostAsync("/api/auth/mfa/verify", new { mfaToken, code = user.NextCode() })).StatusCode);
    }

    [Fact]
    public async Task An_authenticator_code_works_once()
    {
        var user = await Api.CreateReadyUserAsync("replay", ExamAdmin);
        var mfaToken = await user.PasswordStepAsync("verify");
        var code = user.NextCode();
        Assert.Equal(OK, (await user.PostAsync("/api/auth/mfa/verify", new { mfaToken, code })).StatusCode);
        Assert.Equal(UnprocessableEntity, (await user.PostAsync("/api/auth/mfa/verify", new { mfaToken, code })).StatusCode);
    }

    [Fact]
    public async Task A_recovery_code_works_once_and_regenerating_replaces_the_rest()
    {
        var user = await Api.CreateReadyUserAsync("recovery", ExamAdmin);
        Assert.Equal(10, user.RecoveryCodes.Count);
        async Task<HttpStatusCode> Use(string recoveryCode) => (await user.PostAsync("/api/auth/mfa/recovery",
            new { mfaToken = await user.PasswordStepAsync("verify"), recoveryCode })).StatusCode;

        Assert.Equal(OK, await Use(user.RecoveryCodes[0].ToLowerInvariant()));
        Assert.Equal(UnprocessableEntity, await Use(user.RecoveryCodes[0]));
        Assert.Equal(OK, (await user.PostAsync("/api/auth/mfa/recovery-codes", new { code = user.NextCode() })).StatusCode);
        Assert.Equal(UnprocessableEntity, await Use(user.RecoveryCodes[1]));
    }

    [Fact]
    public async Task Replaying_an_old_refresh_token_ends_the_session()
    {
        var user = await Api.CreateReadyUserAsync("stolen", ExamAdmin);
        var stolen = (await user.RefreshAsync()).Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        await user.RefreshAsync();
        Api.Clock.Advance(TimeSpan.FromMinutes(1));

        using var thief = Api.Server.CreateClient();
        thief.BaseAddress = new Uri("https://localhost");
        thief.DefaultRequestHeaders.Add("Cookie", stolen);
        Assert.Equal(Unauthorized, (await thief.PostAsync("/api/auth/refresh", null)).StatusCode);
        Assert.Equal(Unauthorized, (await user.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Sessions_end_on_logout_idle_timeout_and_absolute_limit()
    {
        var user = await Api.CreateReadyUserAsync("session", ExamAdmin);
        Assert.Equal(NoContent, (await user.PostAsync("/api/auth/logout")).StatusCode);
        Assert.Equal(Unauthorized, (await user.GetAsync("/api/auth/me")).StatusCode);

        await user.SignInAsync();
        Api.Clock.Advance(TimeSpan.FromMinutes(11));
        Assert.Equal(Unauthorized, (await user.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(OK, (await user.RefreshAsync()).StatusCode);
        Api.Clock.Advance(TimeSpan.FromMinutes(31));
        Assert.Equal(Unauthorized, (await user.RefreshAsync()).StatusCode);

        // Active for 9 h 35 min, then past the 10 hour limit although never idle for 30 minutes.
        await user.SignInAsync();
        for (var i = 0; i < 23; i++)
        {
            Api.Clock.Advance(TimeSpan.FromMinutes(25));
            Assert.Equal(OK, (await user.RefreshAsync()).StatusCode);
        }
        Api.Clock.Advance(TimeSpan.FromMinutes(26));
        Assert.Equal(Unauthorized, (await user.RefreshAsync()).StatusCode);
    }

    [Fact]
    public async Task Emailed_reset_link_works_once_and_never_reveals_unknown_accounts()
    {
        var user = await Api.CreateReadyUserAsync("forgot", ExamAdmin);
        Assert.Equal(Accepted, (await user.PostAsync("/api/auth/forgot-password", new { usernameOrEmail = "nobody-here" })).StatusCode);
        Assert.Equal(Accepted, (await user.PostAsync("/api/auth/forgot-password", new { usernameOrEmail = "forgot@gradex.test" })).StatusCode);
        var token = Assert.Single(Api.Email.Messages).Body.Split("/reset-password#")[1].Split('\n')[0].Trim();

        Assert.Equal(BadRequest, (await user.PostAsync("/api/auth/reset-password", new { token, newPassword = "weak" })).StatusCode);
        Assert.Equal(NoContent, (await user.PostAsync("/api/auth/reset-password", new { token, newPassword = "Reset#Password1" })).StatusCode);
        Assert.Equal(UnprocessableEntity, (await user.PostAsync("/api/auth/reset-password", new { token, newPassword = "Reset#Password2" })).StatusCode);
        Assert.Equal(Unauthorized, (await user.GetAsync("/api/auth/me")).StatusCode);
        user.Password = "Reset#Password1";
        await user.PasswordStepAsync("verify");
    }
}
