using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Auth;

public sealed record RefreshSessionCommand(string? RefreshToken) : IRequest<SessionDto>;
public sealed record LogoutCommand(string? RefreshToken) : IRequest;
public sealed record GetMyAccountQuery : IRequest<MyAccountDto>;

public sealed record MyAccountDto(
    string Username, string FullName, string Email, string? PhoneNumber, IReadOnlyList<string> Roles,
    DateTime? LastLoginAt, DateTime? PasswordChangedAt, bool MfaEnabled, int RecoveryCodesRemaining);

internal sealed class RefreshSessionHandler(
    IApplicationDbContext db, ITokenService tokens, SessionIssuer sessions, AuditService audit, TimeProvider clock)
    : IRequestHandler<RefreshSessionCommand, SessionDto>
{
    /// <summary>Two tabs, or a retry after a lost response, may legitimately present the same token within seconds.</summary>
    private static readonly TimeSpan ReuseGrace = TimeSpan.FromSeconds(30);

    public async Task<SessionDto> Handle(RefreshSessionCommand request, CancellationToken ct)
    {
        const string expired = "Your session has ended. Please sign in again.";
        if (string.IsNullOrEmpty(request.RefreshToken)) throw new AuthenticationFailedException(expired);

        var now = clock.GetUtcNow().UtcDateTime;
        var hash = tokens.HashToken(request.RefreshToken);
        var token = await db.RefreshTokens.Include(t => t.Session.User).FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null || token.Session.RevokedAt is not null || token.Session.ExpiresAt <= now || !token.Session.User.IsActive)
            throw new AuthenticationFailedException(expired);

        if (token.UsedAt is { } usedAt && now - usedAt > ReuseGrace)
        {
            // An old token came back: someone may have copied it. Neither holder can be trusted, so end the session.
            token.Session.Revoke("Refresh token reused", now);
            audit.Add(AuditActions.SessionRevoked, "Session ended because an old refresh token was reused.",
                target: token.Session.User, actor: token.Session.User, succeeded: false);
            await db.SaveChangesAsync(ct);
            throw new AuthenticationFailedException(expired);
        }

        if (token.ExpiresAt <= now) throw new AuthenticationFailedException(expired);

        token.UsedAt ??= now;
        var result = await sessions.IssueTokensAsync(token.Session.User, token.Session, ct);
        await db.SaveChangesAsync(ct);
        return result;
    }
}

internal sealed class LogoutHandler(IApplicationDbContext db, ITokenService tokens, AuditService audit, TimeProvider clock)
    : IRequestHandler<LogoutCommand>
{
    public async Task Handle(LogoutCommand request, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(request.RefreshToken)) return;
        var hash = tokens.HashToken(request.RefreshToken);
        var token = await db.RefreshTokens.Include(t => t.Session.User).FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null || token.Session.RevokedAt is not null) return;

        var user = token.Session.User;
        token.Session.Revoke("Signed out", clock.GetUtcNow().UtcDateTime);
        audit.Add(AuditActions.Logout, "Signed out.", target: user, actor: user);
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class GetMyAccountHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyAccountQuery, MyAccountDto>
{
    public Task<MyAccountDto> Handle(GetMyAccountQuery request, CancellationToken ct)
    {
        var id = currentUser.RequireUserId();
        return db.Users.Where(u => u.Id == id).Select(u => new MyAccountDto(
            u.Username, u.FullName, u.Email, u.PhoneNumber,
            u.UserRoles.Where(ur => ur.Role.IsActive).OrderBy(ur => ur.RoleId).Select(ur => ur.Role.Name).ToList(),
            u.LastLoginAt, u.PasswordChangedAt, u.MfaEnabled, u.RecoveryCodes.Count(c => c.UsedAt == null))).FirstAsync(ct);
    }
}
