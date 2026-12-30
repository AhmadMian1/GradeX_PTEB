using System.Text.Json.Serialization;
using GradeX.Application.Common;
using GradeX.Domain.Auditing;
using GradeX.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GradeX.Application.Security;

public sealed record SignedInUserDto(
    int Id, string Username, string FullName, IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions, bool MustChangePassword);

public sealed record SessionDto(string AccessToken, DateTime AccessTokenExpiresAt, int IdleTimeoutMinutes, SignedInUserDto User)
{
    /// <summary>Travels only in the HttpOnly cookie, never in the response body.</summary>
    [JsonIgnore] public string RefreshToken { get; init; } = "";
}

public sealed class SessionIssuer(
    IApplicationDbContext db, ITokenService tokens, AuditService audit, ICurrentUser currentUser, TimeProvider clock,
    IOptions<SecurityOptions> options)
{
    private readonly SecurityOptions _options = options.Value;

    /// <summary>Opens a session after both factors succeeded. The caller saves.</summary>
    public async Task<SessionDto> OpenAsync(User user, string method, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        user.ClearLockout();
        user.LastLoginAt = now;

        var session = new UserSession
        {
            Id = Guid.CreateVersion7(), UserId = user.Id, CreatedAt = now, ExpiresAt = now.AddHours(_options.SessionHours),
            IpAddress = currentUser.IpAddress,
            UserAgent = currentUser.UserAgent is { Length: > 300 } ua ? ua[..300] : currentUser.UserAgent
        };
        db.UserSessions.Add(session);
        audit.Add(AuditActions.Login, $"Signed in with {method}.", target: user, actor: user);
        return await IssueTokensAsync(user, session, ct);
    }

    public async Task<SessionDto> IssueTokensAsync(User user, UserSession session, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var refresh = tokens.CreateOpaqueToken();
        var idleExpiry = now.AddMinutes(_options.IdleTimeoutMinutes);
        db.RefreshTokens.Add(new RefreshToken
        {
            SessionId = session.Id, TokenHash = tokens.HashToken(refresh), CreatedAt = now,
            ExpiresAt = idleExpiry < session.ExpiresAt ? idleExpiry : session.ExpiresAt
        });

        var (access, expires) = tokens.CreateAccessToken(user, session.Id);
        return new SessionDto(access, expires, _options.IdleTimeoutMinutes, await DescribeAsync(user, ct)) { RefreshToken = refresh };
    }

    private async Task<SignedInUserDto> DescribeAsync(User user, CancellationToken ct)
    {
        var roles = await db.UserRoles.Where(ur => ur.UserId == user.Id && ur.Role.IsActive)
            .OrderBy(ur => ur.RoleId).Select(ur => ur.Role.Name).ToListAsync(ct);
        IReadOnlyList<string> permissions = user.MustChangePassword ? [] : await db.EffectivePermissionsAsync(user.Id, ct);
        return new SignedInUserDto(user.Id, user.Username, user.FullName, roles, permissions, user.MustChangePassword);
    }
}

public static class PermissionQueries
{
    /// <summary>
    /// The permissions of the user's active roles. From the Exam Admin role, only those the Super Admin gave this person
    /// (UserPermissions) and <see cref="SystemRoles.AlwaysGranted"/> count (user decision, 2026-12-30).
    /// </summary>
    public static async Task<IReadOnlyList<string>> EffectivePermissionsAsync(this IApplicationDbContext db, int userId, CancellationToken ct)
    {
        var always = SystemRoles.AlwaysGranted;
        var codes = await db.UserRoles.Where(ur => ur.UserId == userId && ur.Role.IsActive)
            .SelectMany(ur => ur.Role.RolePermissions.Where(rp => ur.RoleId != SystemRoles.ExamAdminId || always.Contains(rp.Permission.Code)
                || db.UserPermissions.Any(up => up.UserId == userId && up.PermissionId == rp.PermissionId)))
            .Select(rp => rp.Permission.Code).Distinct().ToListAsync(ct);
        return [.. codes.Order()];
    }
}
