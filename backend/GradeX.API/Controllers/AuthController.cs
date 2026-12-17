using GradeX.API.Security;
using GradeX.Application.Features.Auth;
using GradeX.Application.Security;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GradeX.API.Controllers;

[ApiController, Route("api/auth"), Produces("application/json")]
public sealed class AuthController(ISender mediator) : ControllerBase
{
    private const string RefreshCookie = "gradex_refresh";

    public sealed record MfaTokenRequest(string MfaToken);
    public sealed record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes);

    /// <summary>Step 1: check the username and password. Returns a short-lived token for the MFA step, not access.</summary>
    [HttpPost("login"), AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Auth)]
    public Task<LoginResult> Login(LoginCommand command, CancellationToken ct) => mediator.Send(command, ct);

    /// <summary>First sign-in: creates an authenticator secret and returns its QR code.</summary>
    [HttpPost("mfa/enroll"), AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Auth)]
    public Task<MfaEnrollmentDto> StartEnrollment(MfaTokenRequest request, CancellationToken ct) =>
        mediator.Send(new StartMfaEnrollmentCommand(request.MfaToken), ct);

    /// <summary>Confirms enrollment with the first code, opens a session and returns the recovery codes once.</summary>
    [HttpPost("mfa/enroll/confirm"), AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<MfaEnrollmentCompletedDto> ConfirmEnrollment(ConfirmMfaEnrollmentCommand command, CancellationToken ct)
    {
        var result = await mediator.Send(command, ct);
        SetRefreshCookie(result.Session);
        return result;
    }

    /// <summary>Step 2: check the authenticator code and open a session.</summary>
    [HttpPost("mfa/verify"), AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<SessionDto> VerifyMfa(VerifyMfaCommand command, CancellationToken ct) =>
        SetRefreshCookie(await mediator.Send(command, ct));

    /// <summary>Step 2 without the phone: use one of the single-use recovery codes.</summary>
    [HttpPost("mfa/recovery"), AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<SessionDto> UseRecoveryCode(UseRecoveryCodeCommand command, CancellationToken ct) =>
        SetRefreshCookie(await mediator.Send(command, ct));

    /// <summary>Exchanges the refresh cookie for a new access token and a new cookie.</summary>
    [HttpPost("refresh"), AllowAnonymous]
    public async Task<SessionDto> Refresh(CancellationToken ct) =>
        SetRefreshCookie(await mediator.Send(new RefreshSessionCommand(Request.Cookies[RefreshCookie]), ct));

    /// <summary>Ends the session immediately. Works even if the access token has already expired.</summary>
    [HttpPost("logout"), AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await mediator.Send(new LogoutCommand(Request.Cookies[RefreshCookie]), ct);
        Response.Cookies.Delete(RefreshCookie, CookieOptions);
        return NoContent();
    }

    /// <summary>Emails a reset link if the account exists. The response is the same either way.</summary>
    [HttpPost("forgot-password"), AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordCommand command, CancellationToken ct)
    {
        await mediator.Send(command, ct);
        return Accepted();
    }

    /// <summary>Sets a new password using an emailed token and signs out every session.</summary>
    [HttpPost("reset-password"), AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> ResetPassword(ResetPasswordCommand command, CancellationToken ct)
    {
        await mediator.Send(command, ct);
        return NoContent();
    }

    /// <summary>The signed-in user's own account details.</summary>
    [HttpGet("me")]
    public Task<MyAccountDto> Me(CancellationToken ct) => mediator.Send(new GetMyAccountQuery(), ct);

    /// <summary>Changes the caller's own password and signs out their other sessions.</summary>
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordCommand command, CancellationToken ct)
    {
        await mediator.Send(command, ct);
        return NoContent();
    }

    /// <summary>Replaces all recovery codes. Requires a current authenticator code.</summary>
    [HttpPost("mfa/recovery-codes")]
    public async Task<RecoveryCodesResponse> RegenerateRecoveryCodes(RegenerateRecoveryCodesCommand command, CancellationToken ct) =>
        new(await mediator.Send(command, ct));

    private SessionDto SetRefreshCookie(SessionDto session)
    {
        Response.Cookies.Append(RefreshCookie, session.RefreshToken, CookieOptions);
        return session;
    }

    // No expiry: the browser drops it when closed. SameSite=Strict blocks cross-site use. Browsers treat localhost as secure.
    private static CookieOptions CookieOptions => new()
    {
        HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/api/auth", IsEssential = true
    };
}
