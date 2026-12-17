using System.ComponentModel.DataAnnotations;

namespace GradeX.Application.Security;

public sealed class SecurityOptions
{
    public const string Section = "Security";

    /// <summary>Base64, at least 32 bytes. Signs access tokens.</summary>
    [Required] public string JwtSigningKey { get; set; } = "";
    /// <summary>Base64, exactly 32 bytes. Encrypts authenticator secrets; losing it forces everyone to re-enroll.</summary>
    [Required] public string EncryptionKey { get; set; } = "";
    [Required] public string Issuer { get; set; } = "GradeX";
    /// <summary>Address of the Angular app, used in password-reset links.</summary>
    [Required, Url] public string PublicUrl { get; set; } = "";

    [Range(1, 60)] public int AccessTokenMinutes { get; set; } = 10;
    [Range(5, 480)] public int IdleTimeoutMinutes { get; set; } = 30;
    [Range(1, 24)] public int SessionHours { get; set; } = 10;
    [Range(1, 15)] public int MfaTokenMinutes { get; set; } = 10;
    [Range(3, 20)] public int MaxFailedAttempts { get; set; } = 5;
    [Range(1, 1440)] public int LockoutMinutes { get; set; } = 15;
    [Range(5, 1440)] public int PasswordResetMinutes { get; set; } = 30;
    /// <summary>Requests per minute per IP address on the anonymous auth endpoints.</summary>
    [Range(1, 100000)] public int AuthRequestsPerMinute { get; set; } = 60;
}
