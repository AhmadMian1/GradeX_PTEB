using GradeX.Domain.Common;

namespace GradeX.Domain.Identity;

public class User : AuditableEntity
{
    public required string Username { get; set; }
    public required string FullName { get; set; }
    public required string Email { get; set; }
    public string? PhoneNumber { get; set; }

    public string PasswordHash { get; set; } = string.Empty;
    public bool MustChangePassword { get; set; }
    public DateTime? PasswordChangedAt { get; set; }

    public int FailedLoginCount { get; set; }
    public DateTime? LockoutEndAt { get; set; }
    public DateTime? LastLoginAt { get; set; }

    public bool MfaEnabled { get; set; }
    /// <summary>AES-GCM encrypted TOTP secret. Holds the unconfirmed secret while enrollment is in progress.</summary>
    public string? MfaSecretEncrypted { get; set; }
    /// <summary>Last accepted TOTP time step; a code can never be used twice.</summary>
    public long? MfaLastUsedStep { get; set; }

    /// <summary>Changes whenever credentials change, which invalidates outstanding MFA challenges.</summary>
    public Guid SecurityStamp { get; set; } = Guid.NewGuid();

    /// <summary>When an unused account was deleted. The row stays because the audit log names it; it can never sign in again.</summary>
    public DateTime? DeletedAt { get; set; }
    public int? DeletedBy { get; set; }

    public ICollection<UserRole> UserRoles { get; set; } = [];
    /// <summary>For an Exam Admin: which of the Exam Admin role's permissions this person holds.</summary>
    public ICollection<UserPermission> GrantedPermissions { get; set; } = [];
    public ICollection<MfaRecoveryCode> RecoveryCodes { get; set; } = [];

    public bool IsDeleted => DeletedAt is not null;

    public bool IsLockedOut(DateTime utcNow) => LockoutEndAt is { } end && end > utcNow;

    public void ClearMfa()
    {
        MfaEnabled = false;
        MfaSecretEncrypted = null;
        MfaLastUsedStep = null;
        SecurityStamp = Guid.NewGuid();
    }

    public void SetPassword(string hash, bool mustChange, DateTime utcNow)
    {
        PasswordHash = hash;
        MustChangePassword = mustChange;
        PasswordChangedAt = utcNow;
        SecurityStamp = Guid.NewGuid();
    }

    public void ClearLockout()
    {
        FailedLoginCount = 0;
        LockoutEndAt = null;
    }
}
