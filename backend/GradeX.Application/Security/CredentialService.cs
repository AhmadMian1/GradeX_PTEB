using GradeX.Application.Common;
using GradeX.Domain.Auditing;
using GradeX.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GradeX.Application.Security;

/// <summary>Rules shared by every flow that checks or replaces a credential.</summary>
public sealed class CredentialService(
    IApplicationDbContext db, IPasswordService passwords, ITokenService tokens, AuditService audit, TimeProvider clock,
    IOptions<SecurityOptions> options)
{
    private readonly SecurityOptions _options = options.Value;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>
    /// Counts a failed password or MFA attempt and locks the account at the limit. The increment is a single
    /// SQL statement so parallel guesses cannot slip past the counter.
    /// </summary>
    public async Task RegisterFailureAsync(User user, CancellationToken ct)
    {
        var now = Now;
        var lockUntil = now.AddMinutes(_options.LockoutMinutes);
        var max = _options.MaxFailedAttempts;

        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.FailedLoginCount, u => u.LockoutEndAt != null && u.LockoutEndAt <= now ? 1 : u.FailedLoginCount + 1)
            .SetProperty(u => u.LockoutEndAt, u =>
                u.LockoutEndAt != null && u.LockoutEndAt <= now ? null
                : u.LockoutEndAt == null && u.FailedLoginCount + 1 >= max ? lockUntil
                : u.LockoutEndAt), ct);

        if (await db.Users.AnyAsync(u => u.Id == user.Id && u.LockoutEndAt == lockUntil, ct))
            audit.Add(AuditActions.AccountLocked, $"Account locked for {_options.LockoutMinutes} minutes after {max} failed attempts.",
                target: user, actor: user, succeeded: false);
    }

    /// <summary>Sets the password, closes other sessions and cancels outstanding reset links.</summary>
    public async Task ReplacePasswordAsync(User user, string newPassword, bool mustChange, string reason, Guid? keepSessionId, CancellationToken ct)
    {
        user.SetPassword(passwords.Hash(newPassword), mustChange, Now);
        user.ClearLockout();
        await RevokeSessionsAsync(user.Id, reason, keepSessionId, ct);

        var pending = await db.PasswordResetTokens.Where(t => t.UserId == user.Id && t.UsedAt == null).ToListAsync(ct);
        foreach (var token in pending) token.UsedAt = Now;
    }

    public async Task RevokeSessionsAsync(int userId, string reason, Guid? keepSessionId, CancellationToken ct)
    {
        var now = Now;
        var sessions = await db.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now).ToListAsync(ct);
        foreach (var session in sessions.Where(s => s.Id != keepSessionId)) session.Revoke(reason, now);
    }

    /// <summary>Replaces all recovery codes and returns the new ones in plain text, the only time they are visible.</summary>
    public async Task<IReadOnlyList<string>> IssueRecoveryCodesAsync(User user, CancellationToken ct)
    {
        db.MfaRecoveryCodes.RemoveRange(await db.MfaRecoveryCodes.Where(c => c.UserId == user.Id).ToListAsync(ct));
        var codes = Enumerable.Range(0, 10).Select(_ => RecoveryCodes.Generate()).ToList();
        db.MfaRecoveryCodes.AddRange(codes.Select(c => new MfaRecoveryCode
        {
            UserId = user.Id, CodeHash = tokens.HashToken(RecoveryCodes.Normalize(c)), CreatedAt = Now
        }));
        return codes;
    }
}

public static class RecoveryCodes
{
    // No 0/O or 1/I/L, so codes survive being written down.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string Generate()
    {
        var chars = System.Security.Cryptography.RandomNumberGenerator.GetString(Alphabet, 12);
        return $"{chars[..4]}-{chars[4..8]}-{chars[8..]}";
    }

    public static string Normalize(string code) =>
        new([.. code.ToUpperInvariant().Where(char.IsLetterOrDigit)]);
}
