namespace GradeX.Domain.Identity;

/// <summary>One signed-in device. Access tokens are only honoured while their session is open.</summary>
public class UserSession
{
    public Guid Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    /// <summary>Absolute limit. Refreshing never extends it.</summary>
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? RevokedReason { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];

    public void Revoke(string reason, DateTime utcNow)
    {
        if (RevokedAt is not null) return;
        RevokedAt = utcNow;
        RevokedReason = reason;
    }
}

public class RefreshToken
{
    public long Id { get; set; }
    public Guid SessionId { get; set; }
    public UserSession Session { get; set; } = null!;
    /// <summary>SHA-256 of the token. The raw value exists only in the browser's HttpOnly cookie.</summary>
    public required string TokenHash { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    /// <summary>Set when the token is exchanged for a new one.</summary>
    public DateTime? UsedAt { get; set; }
}

public class PasswordResetToken
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public required string TokenHash { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
}

public class MfaRecoveryCode
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public required string CodeHash { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UsedAt { get; set; }
}
