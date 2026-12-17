using GradeX.Application.Security;
using Microsoft.Extensions.Options;

namespace GradeX.Infrastructure.Security;

/// <summary>Stops the API from starting with missing or weak keys.</summary>
public sealed class SecurityOptionsValidator : IValidateOptions<SecurityOptions>
{
    public ValidateOptionsResult Validate(string? name, SecurityOptions options)
    {
        var errors = new List<string>();
        if (KeyLength(options.JwtSigningKey) < 32)
            errors.Add("Security:JwtSigningKey must be base64 for at least 32 random bytes. Run deployment/setup-dev.ps1.");
        if (KeyLength(options.EncryptionKey) != 32)
            errors.Add("Security:EncryptionKey must be base64 for exactly 32 random bytes. Run deployment/setup-dev.ps1.");
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    private static int KeyLength(string value)
    {
        var buffer = new byte[value.Length];
        return Convert.TryFromBase64String(value, buffer, out var length) ? length : 0;
    }
}
