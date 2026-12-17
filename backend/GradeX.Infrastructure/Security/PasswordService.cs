using System.Security.Cryptography;
using GradeX.Application.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace GradeX.Infrastructure.Security;

/// <summary>PBKDF2-HMAC-SHA512 with a random salt per password, in the ASP.NET Core Identity format.</summary>
public sealed class PasswordService : IPasswordService
{
    private const int Iterations = 210_000; // OWASP recommendation for PBKDF2-HMAC-SHA512
    private static readonly object NoUser = new();
    private readonly PasswordHasher<object> _hasher = new(Options.Create(new PasswordHasherOptions { IterationCount = Iterations }));
    private readonly Lazy<string> _dummyHash;

    public PasswordService() => _dummyHash = new Lazy<string>(() => Hash(GenerateTemporary()));

    public string Hash(string password) => _hasher.HashPassword(NoUser, password);

    public bool Verify(string? hash, string password)
    {
        var ok = _hasher.VerifyHashedPassword(NoUser, hash ?? _dummyHash.Value, password) != PasswordVerificationResult.Failed;
        return ok && hash is not null;
    }

    public string GenerateTemporary()
    {
        // Ambiguous characters are left out because these are read aloud or copied by hand.
        const string upper = "ABCDEFGHJKMNPQRSTUVWXYZ", lower = "abcdefghjkmnpqrstuvwxyz", digits = "23456789", symbols = "@#%+=?";
        var chars = (RandomNumberGenerator.GetString(upper, 4) + RandomNumberGenerator.GetString(lower, 5)
            + RandomNumberGenerator.GetString(digits, 3) + RandomNumberGenerator.GetString(symbols, 2)).ToCharArray();
        RandomNumberGenerator.Shuffle(chars.AsSpan());
        return new string(chars);
    }
}
