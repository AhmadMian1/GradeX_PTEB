using FluentValidation;
using GradeX.Application.Security;
using GradeX.Domain.Identity;
using GradeX.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace GradeX.UnitTests;

public sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

public class TotpServiceTests
{
    // RFC 6238 appendix B secret "12345678901234567890"; 6-digit forms of the published SHA-1 vectors.
    private const string Secret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

    private static TotpService At(long unixTime) => new(new FixedClock(DateTimeOffset.FromUnixTimeSeconds(unixTime)));

    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(2000000000, "279037")]
    public void Accepts_rfc6238_vectors(long unixTime, string code) =>
        Assert.Equal(unixTime / 30, At(unixTime).Verify(Secret, code, null));

    [Fact]
    public void Rejects_a_code_that_was_already_used()
    {
        var step = At(59).Verify(Secret, "287082", null);
        Assert.Null(At(59).Verify(Secret, "287082", step));
    }

    [Theory]
    [InlineData(30, true)]
    [InlineData(90, false)]
    public void Tolerates_one_step_of_clock_drift(int secondsLate, bool accepted) =>
        Assert.Equal(accepted, At(59 + secondsLate).Verify(Secret, "287082", null) is not null);
}

public class CryptographyTests
{
    private static readonly SecurityOptions Valid = new()
    {
        EncryptionKey = Convert.ToBase64String(new byte[32]), JwtSigningKey = Convert.ToBase64String(new byte[32])
    };
    private readonly SecretProtector _protector = new(Options.Create(Valid));

    [Fact]
    public void Protected_secrets_round_trip_and_differ_each_time()
    {
        var first = _protector.Protect("SECRET");
        Assert.NotEqual(first, _protector.Protect("SECRET"));
        Assert.Equal("SECRET", _protector.Unprotect(first));
    }

    [Fact]
    public void Tampered_secrets_are_rejected()
    {
        var bytes = Convert.FromBase64String(_protector.Protect("SECRET"));
        bytes[^1] ^= 1;
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() => _protector.Unprotect(Convert.ToBase64String(bytes)));
    }

    [Fact]
    public void Weak_keys_stop_the_application()
    {
        var weak = new SecurityOptions { EncryptionKey = "short", JwtSigningKey = Convert.ToBase64String(new byte[16]) };
        Assert.Equal(2, new SecurityOptionsValidator().Validate(null, weak).Failures!.Count());
        Assert.True(new SecurityOptionsValidator().Validate(null, Valid).Succeeded);
    }

    [Fact]
    public void Passwords_verify_and_an_unknown_user_never_does()
    {
        var passwords = new PasswordService();
        var hash = passwords.Hash("Correct#Horse1");
        Assert.True(passwords.Verify(hash, "Correct#Horse1"));
        Assert.False(passwords.Verify(hash, "correct#horse1"));
        Assert.False(passwords.Verify(null, "anything"));
    }
}

public class PasswordPolicyTests
{
    private sealed record Box(string Password);
    private sealed class BoxValidator : AbstractValidator<Box> { public BoxValidator() => RuleFor(b => b.Password).StrongPassword(); }

    [Theory]
    [InlineData("Good#Pass12", true)]
    [InlineData("Sh0rt#", false)]
    [InlineData("nouppercase1#", false)]
    [InlineData("NOLOWERCASE1#", false)]
    [InlineData("NoDigitsHere#", false)]
    [InlineData("NoSymbols1234", false)]
    public void Enforces_every_rule(string password, bool valid) =>
        Assert.Equal(valid, new BoxValidator().Validate(new Box(password)).IsValid);

    [Fact]
    public void Generated_temporary_passwords_satisfy_the_policy()
    {
        var passwords = new PasswordService();
        for (var i = 0; i < 200; i++)
            Assert.True(new BoxValidator().Validate(new Box(passwords.GenerateTemporary())).IsValid);
    }
}

public class PermissionTests
{
    [Fact]
    public void Ids_and_codes_are_unique()
    {
        Assert.Equal(Permissions.All.Count, Permissions.All.Select(p => p.Id).Distinct().Count());
        Assert.Equal(Permissions.All.Count, Permissions.All.Select(p => p.Code).Distinct().Count());
    }

    [Fact]
    public void Super_admin_holds_everything_and_student_nothing()
    {
        Assert.Equal(Permissions.All.Count, SystemRoles.DefaultPermissions[SystemRoles.SuperAdminId].Length);
        Assert.Empty(SystemRoles.DefaultPermissions[SystemRoles.StudentId]);
    }

    [Fact]
    public void Guard_blocks_administrative_permissions_the_actor_lacks_but_allows_operational_ones()
    {
        var held = new HashSet<string> { Permissions.UsersView };
        Assert.True(PrivilegeGuard.Exceeds([Permissions.RolesManage], held));
        Assert.False(PrivilegeGuard.Exceeds([Permissions.UsersView], held));
        Assert.False(PrivilegeGuard.Exceeds([Permissions.DashboardView], held));
    }

    [Fact]
    public void Recovery_codes_ignore_case_and_separators()
    {
        var code = RecoveryCodes.Generate();
        Assert.Equal(RecoveryCodes.Normalize(code), RecoveryCodes.Normalize(code.ToLowerInvariant().Replace('-', ' ')));
    }
}
