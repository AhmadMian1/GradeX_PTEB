using System.Diagnostics.CodeAnalysis;
using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Auth;

public sealed record MfaEnrollmentDto(string QrCodeDataUrl, string ManualKey, string AccountName);
public sealed record MfaEnrollmentCompletedDto(SessionDto Session, IReadOnlyList<string> RecoveryCodes);

public sealed record StartMfaEnrollmentCommand(string MfaToken) : IRequest<MfaEnrollmentDto>;
public sealed record ConfirmMfaEnrollmentCommand(string MfaToken, string Code) : IRequest<MfaEnrollmentCompletedDto>;
public sealed record VerifyMfaCommand(string MfaToken, string Code) : IRequest<SessionDto>;
public sealed record UseRecoveryCodeCommand(string MfaToken, string RecoveryCode) : IRequest<SessionDto>;
public sealed record RegenerateRecoveryCodesCommand(string Code) : IRequest<IReadOnlyList<string>>;

internal static class MfaRules
{
    public static void TotpCode<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Matches("^[0-9]{6}$").WithMessage("Enter the 6-digit code from your authenticator app.");
}

internal sealed class ConfirmMfaEnrollmentValidator : AbstractValidator<ConfirmMfaEnrollmentCommand>
{
    public ConfirmMfaEnrollmentValidator() => RuleFor(c => c.Code).TotpCode();
}
internal sealed class VerifyMfaValidator : AbstractValidator<VerifyMfaCommand>
{
    public VerifyMfaValidator() => RuleFor(c => c.Code).TotpCode();
}
internal sealed class UseRecoveryCodeValidator : AbstractValidator<UseRecoveryCodeCommand>
{
    public UseRecoveryCodeValidator() => RuleFor(c => c.RecoveryCode).NotEmpty().MaximumLength(30);
}
internal sealed class RegenerateRecoveryCodesValidator : AbstractValidator<RegenerateRecoveryCodesCommand>
{
    public RegenerateRecoveryCodesValidator() => RuleFor(c => c.Code).TotpCode();
}

/// <summary>Checks shared by all second-factor handlers.</summary>
public sealed class MfaService(
    IApplicationDbContext db, ITokenService tokens, ITotpService totp, ISecretProtector protector,
    CredentialService credentials, AuditService audit, TimeProvider clock)
{
    private const string Expired = "Your sign-in attempt has expired. Please sign in again.";

    public async Task<User> LoadChallengedUserAsync(string mfaToken, bool mfaEnabled, CancellationToken ct)
    {
        var challenge = await tokens.ReadMfaTokenAsync(mfaToken) ?? throw new AuthenticationFailedException(Expired);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == challenge.UserId, ct);
        if (user is null || !user.IsActive || user.SecurityStamp != challenge.SecurityStamp || user.MfaEnabled != mfaEnabled)
            throw new AuthenticationFailedException(Expired);
        EnsureNotLocked(user);
        return user;
    }

    /// <summary>Accepts the code or records the failure and throws. An accepted code cannot be replayed.</summary>
    public async Task VerifyCodeAsync(User user, string code, CancellationToken ct)
    {
        EnsureNotLocked(user);
        var step = user.MfaSecretEncrypted is null
            ? null
            : totp.Verify(protector.Unprotect(user.MfaSecretEncrypted), code, user.MfaLastUsedStep);
        if (step is null) await FailAsync(user, "That code is not valid. Wait for a new code and try again.", ct);
        user.MfaLastUsedStep = step;
    }

    [DoesNotReturn]
    public async Task FailAsync(User user, string message, CancellationToken ct)
    {
        await credentials.RegisterFailureAsync(user, ct);
        audit.Add(AuditActions.MfaFailed, "Second-factor verification failed.", target: user, actor: user, succeeded: false);
        await db.SaveChangesAsync(ct);
        throw new BusinessRuleException(message);
    }

    private void EnsureNotLocked(User user)
    {
        if (user.IsLockedOut(clock.GetUtcNow().UtcDateTime))
            throw new BusinessRuleException("Too many failed attempts. The account is temporarily locked; try again later.");
    }
}

internal sealed class StartMfaEnrollmentHandler(IApplicationDbContext db, MfaService mfa, ITotpService totp, ISecretProtector protector)
    : IRequestHandler<StartMfaEnrollmentCommand, MfaEnrollmentDto>
{
    public async Task<MfaEnrollmentDto> Handle(StartMfaEnrollmentCommand request, CancellationToken ct)
    {
        var user = await mfa.LoadChallengedUserAsync(request.MfaToken, mfaEnabled: false, ct);
        var secret = totp.GenerateSecret();
        user.MfaSecretEncrypted = protector.Protect(secret);
        user.MfaLastUsedStep = null;
        await db.SaveChangesAsync(ct);

        var grouped = string.Join(' ', secret.Chunk(4).Select(c => new string(c)));
        return new MfaEnrollmentDto(totp.BuildQrCodeDataUrl(secret, user.Username), grouped, user.Username);
    }
}

internal sealed class ConfirmMfaEnrollmentHandler(
    IApplicationDbContext db, MfaService mfa, CredentialService credentials, SessionIssuer sessions, AuditService audit)
    : IRequestHandler<ConfirmMfaEnrollmentCommand, MfaEnrollmentCompletedDto>
{
    public async Task<MfaEnrollmentCompletedDto> Handle(ConfirmMfaEnrollmentCommand request, CancellationToken ct)
    {
        var user = await mfa.LoadChallengedUserAsync(request.MfaToken, mfaEnabled: false, ct);
        await mfa.VerifyCodeAsync(user, request.Code, ct);
        user.MfaEnabled = true;

        var codes = await credentials.IssueRecoveryCodesAsync(user, ct);
        audit.Add(AuditActions.MfaEnrolled, "Authenticator app enrolled.", target: user, actor: user);
        var session = await sessions.OpenAsync(user, "a new authenticator app", ct);
        await db.SaveChangesAsync(ct);
        return new MfaEnrollmentCompletedDto(session, codes);
    }
}

internal sealed class VerifyMfaHandler(IApplicationDbContext db, MfaService mfa, SessionIssuer sessions)
    : IRequestHandler<VerifyMfaCommand, SessionDto>
{
    public async Task<SessionDto> Handle(VerifyMfaCommand request, CancellationToken ct)
    {
        var user = await mfa.LoadChallengedUserAsync(request.MfaToken, mfaEnabled: true, ct);
        await mfa.VerifyCodeAsync(user, request.Code, ct);
        var session = await sessions.OpenAsync(user, "an authenticator code", ct);
        await db.SaveChangesAsync(ct);
        return session;
    }
}

internal sealed class UseRecoveryCodeHandler(
    IApplicationDbContext db, MfaService mfa, ITokenService tokens, SessionIssuer sessions, AuditService audit, TimeProvider clock)
    : IRequestHandler<UseRecoveryCodeCommand, SessionDto>
{
    public async Task<SessionDto> Handle(UseRecoveryCodeCommand request, CancellationToken ct)
    {
        var user = await mfa.LoadChallengedUserAsync(request.MfaToken, mfaEnabled: true, ct);
        var hash = tokens.HashToken(RecoveryCodes.Normalize(request.RecoveryCode));
        var code = await db.MfaRecoveryCodes.FirstOrDefaultAsync(c => c.UserId == user.Id && c.CodeHash == hash && c.UsedAt == null, ct);
        if (code is null) await mfa.FailAsync(user, "That recovery code is not valid or has already been used.", ct);

        code.UsedAt = clock.GetUtcNow().UtcDateTime;
        audit.Add(AuditActions.RecoveryCodeUsed, "A recovery code was used to sign in.", target: user, actor: user);
        var session = await sessions.OpenAsync(user, "a recovery code", ct);
        await db.SaveChangesAsync(ct);
        return session;
    }
}

internal sealed class RegenerateRecoveryCodesHandler(
    IApplicationDbContext db, MfaService mfa, CredentialService credentials, AuditService audit, ICurrentUser currentUser)
    : IRequestHandler<RegenerateRecoveryCodesCommand, IReadOnlyList<string>>
{
    public async Task<IReadOnlyList<string>> Handle(RegenerateRecoveryCodesCommand request, CancellationToken ct)
    {
        var id = currentUser.RequireUserId();
        var user = await db.Users.FirstAsync(u => u.Id == id, ct);
        await mfa.VerifyCodeAsync(user, request.Code, ct);
        var codes = await credentials.IssueRecoveryCodesAsync(user, ct);
        audit.Add(AuditActions.RecoveryCodesRegenerated, "Recovery codes were regenerated.", target: user);
        await db.SaveChangesAsync(ct);
        return codes;
    }
}
