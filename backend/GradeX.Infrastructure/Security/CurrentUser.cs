using GradeX.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Infrastructure.Security;

/// <summary>Scoped holder, filled by the API once the access token and its session have been verified.</summary>
public sealed class CurrentUser : ICurrentUser
{
    public int? UserId { get; private set; }
    public string? Username { get; private set; }
    public Guid? SessionId { get; private set; }
    public IReadOnlySet<string> Permissions { get; private set; } = new HashSet<string>();
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }

    /// <summary>
    /// Reads the session and permissions from the database, so signing out, deactivating an account or changing a
    /// role takes effect on the very next request instead of when the token expires.
    /// </summary>
    public async Task<bool> TryLoadAsync(IApplicationDbContext db, Guid sessionId, DateTime utcNow, CancellationToken ct)
    {
        var session = await db.UserSessions.AsNoTracking()
            .Where(s => s.Id == sessionId && s.RevokedAt == null && s.ExpiresAt > utcNow && s.User.IsActive)
            .Select(s => new { s.UserId, s.User.Username, s.User.MustChangePassword }).FirstOrDefaultAsync(ct);
        if (session is null) return false;

        UserId = session.UserId;
        Username = session.Username;
        SessionId = sessionId;
        // Until a temporary password is replaced, the account can do nothing except replace it.
        Permissions = session.MustChangePassword
            ? new HashSet<string>()
            : await db.EffectivePermissionSetAsync(session.UserId, ct);
        return true;
    }
}

internal static class CurrentUserQueries
{
    public static async Task<HashSet<string>> EffectivePermissionSetAsync(this IApplicationDbContext db, int userId, CancellationToken ct) =>
        [.. await Application.Security.PermissionQueries.EffectivePermissionsAsync(db, userId, ct)];
}
