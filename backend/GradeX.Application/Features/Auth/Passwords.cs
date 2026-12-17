using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GradeX.Application.Features.Auth;

public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : IRequest;
public sealed record ForgotPasswordCommand(string UsernameOrEmail) : IRequest;
public sealed record ResetPasswordCommand(string Token, string NewPassword) : IRequest;

internal sealed class ChangePasswordValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordValidator()
    {
        RuleFor(c => c.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(c => c.NewPassword).StrongPassword();
        RuleFor(c => c.NewPassword).NotEqual(c => c.CurrentPassword).WithMessage("Choose a password different from the current one.");
    }
}
internal sealed class ForgotPasswordValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordValidator() => RuleFor(c => c.UsernameOrEmail).NotEmpty().MaximumLength(256);
}
internal sealed class ResetPasswordValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordValidator()
    {
        RuleFor(c => c.Token).NotEmpty().MaximumLength(200);
        RuleFor(c => c.NewPassword).StrongPassword();
    }
}

internal sealed class ChangePasswordHandler(
    IApplicationDbContext db, IPasswordService passwords, CredentialService credentials, AuditService audit,
    ICurrentUser currentUser, TimeProvider clock) : IRequestHandler<ChangePasswordCommand>
{
    public async Task Handle(ChangePasswordCommand request, CancellationToken ct)
    {
        var id = currentUser.RequireUserId();
        var user = await db.Users.FirstAsync(u => u.Id == id, ct);
        if (user.IsLockedOut(clock.GetUtcNow().UtcDateTime))
            throw new BusinessRuleException("Too many failed attempts. Try again later.");

        if (!passwords.Verify(user.PasswordHash, request.CurrentPassword))
        {
            await credentials.RegisterFailureAsync(user, ct);
            audit.Add(AuditActions.PasswordChanged, "Password change failed: wrong current password.", target: user, succeeded: false);
            await db.SaveChangesAsync(ct);
            throw new BusinessRuleException("The current password is incorrect.");
        }

        await credentials.ReplacePasswordAsync(user, request.NewPassword, mustChange: false, "Password changed", currentUser.SessionId, ct);
        audit.Add(AuditActions.PasswordChanged, "Password changed. Other sessions were signed out.", target: user);
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class ForgotPasswordHandler(
    IApplicationDbContext db, ITokenService tokens, IEmailQueue email, AuditService audit, TimeProvider clock, IOptions<SecurityOptions> options)
    : IRequestHandler<ForgotPasswordCommand>
{
    public async Task Handle(ForgotPasswordCommand request, CancellationToken ct)
    {
        var key = request.UsernameOrEmail.Trim();
        var now = clock.GetUtcNow().UtcDateTime;
        var user = await db.Users.FirstOrDefaultAsync(u => (u.Username == key || u.Email == key) && u.IsActive, ct);

        // The response is the same either way; only the mailbox owner learns whether the account exists.
        if (user is null) return;
        var oneMinuteAgo = now.AddMinutes(-1);
        if (await db.PasswordResetTokens.AnyAsync(t => t.UserId == user.Id && t.CreatedAt > oneMinuteAgo, ct)) return;

        var minutes = options.Value.PasswordResetMinutes;
        var token = tokens.CreateOpaqueToken();
        db.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = user.Id, TokenHash = tokens.HashToken(token), CreatedAt = now, ExpiresAt = now.AddMinutes(minutes)
        });
        audit.Add(AuditActions.PasswordResetRequested, "Password reset link requested.", target: user, actorName: key);
        await db.SaveChangesAsync(ct);

        // The token is in the URL fragment, so it never reaches server or proxy logs.
        var link = $"{options.Value.PublicUrl.TrimEnd('/')}/reset-password#{token}";
        email.Enqueue(new EmailMessage(user.Email, "Reset your GradeX password",
            $"""
            Dear {user.FullName},

            Use this link to choose a new GradeX password. It works once and expires in {minutes} minutes.

            {link}

            If you did not ask for this, ignore this message. Your password has not changed.

            GradeX, Punjab Board of Technical Education
            """));
    }
}

internal sealed class ResetPasswordHandler(
    IApplicationDbContext db, ITokenService tokens, CredentialService credentials, AuditService audit, TimeProvider clock)
    : IRequestHandler<ResetPasswordCommand>
{
    public async Task Handle(ResetPasswordCommand request, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var hash = tokens.HashToken(request.Token);
        var token = await db.PasswordResetTokens.Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash && t.UsedAt == null && t.ExpiresAt > now && t.User.IsActive, ct)
            ?? throw new BusinessRuleException("This reset link is invalid or has expired. Request a new one.");

        token.UsedAt = now;
        await credentials.ReplacePasswordAsync(token.User, request.NewPassword, mustChange: false, "Password reset", null, ct);
        audit.Add(AuditActions.PasswordResetCompleted, "Password reset through an emailed link.", target: token.User, actor: token.User);
        await db.SaveChangesAsync(ct);
    }
}
