using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Auth;

public enum MfaStep { Verify, Enroll }

/// <summary>Result of the password step. No access is granted until the MFA step completes.</summary>
public sealed record LoginResult(MfaStep NextStep, string MfaToken);

public sealed record LoginCommand(string Username, string Password) : IRequest<LoginResult>;

internal sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(c => c.Username).NotEmpty().MaximumLength(100);
        RuleFor(c => c.Password).NotEmpty().MaximumLength(128);
    }
}

internal sealed class LoginHandler(
    IApplicationDbContext db, IPasswordService passwords, ITokenService tokens, CredentialService credentials,
    AuditService audit, TimeProvider clock) : IRequestHandler<LoginCommand, LoginResult>
{
    // Deliberately identical for every failure, so it never reveals whether a username exists or is locked.
    private const string Failure =
        "The username or password is incorrect, or the account is temporarily locked after too many attempts.";

    public async Task<LoginResult> Handle(LoginCommand request, CancellationToken ct)
    {
        var username = request.Username.Trim();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username, ct);
        var passwordOk = passwords.Verify(user?.PasswordHash, request.Password);
        var locked = user?.IsLockedOut(clock.GetUtcNow().UtcDateTime) ?? false;

        if (user is null || locked || !passwordOk)
        {
            var reason = user is null ? "unknown username" : locked ? "account locked" : "wrong password";
            if (user is not null && !locked) await credentials.RegisterFailureAsync(user, ct);
            audit.Add(AuditActions.LoginFailed, $"Sign-in failed: {reason}.", target: user, actorName: username, succeeded: false);
            await db.SaveChangesAsync(ct);
            throw new AuthenticationFailedException(Failure);
        }

        if (!user.IsActive)
        {
            audit.Add(AuditActions.LoginFailed, "Sign-in failed: account deactivated.", target: user, actorName: username, succeeded: false);
            await db.SaveChangesAsync(ct);
            throw new AuthenticationFailedException("This account has been deactivated. Contact your administrator.");
        }

        return new LoginResult(user.MfaEnabled ? MfaStep.Verify : MfaStep.Enroll, tokens.CreateMfaToken(user));
    }
}
