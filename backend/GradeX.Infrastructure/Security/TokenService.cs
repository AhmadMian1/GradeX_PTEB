using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace GradeX.Infrastructure.Security;

public sealed class TokenService(IOptions<SecurityOptions> options, TimeProvider clock) : ITokenService
{
    public const string AccessAudience = "gradex-api";
    private const string MfaAudience = "gradex-mfa";
    private const string StampClaim = "stamp";
    private readonly SecurityOptions _options = options.Value;
    private readonly JsonWebTokenHandler _handler = new() { MapInboundClaims = false };

    public (string Token, DateTime ExpiresAt) CreateAccessToken(User user, Guid sessionId)
    {
        var expires = clock.GetUtcNow().UtcDateTime.AddMinutes(_options.AccessTokenMinutes);
        return (Create(AccessAudience, expires, user, new Claim(JwtRegisteredClaimNames.Sid, sessionId.ToString())), expires);
    }

    public string CreateMfaToken(User user) =>
        Create(MfaAudience, clock.GetUtcNow().UtcDateTime.AddMinutes(_options.MfaTokenMinutes), user,
            new Claim(StampClaim, user.SecurityStamp.ToString()));

    public async Task<(int UserId, Guid SecurityStamp)?> ReadMfaTokenAsync(string token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        var result = await _handler.ValidateTokenAsync(token, ValidationParameters(_options, MfaAudience, clock));
        if (!result.IsValid) return null;
        var jwt = (JsonWebToken)result.SecurityToken;
        return (int.Parse(jwt.Subject), Guid.Parse(jwt.GetClaim(StampClaim).Value));
    }

    public string CreateOpaqueToken() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

    /// <summary>A plain hash is enough here: the inputs are long random values, not guessable passwords.</summary>
    public string HashToken(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static TokenValidationParameters ValidationParameters(SecurityOptions options, string audience, TimeProvider clock) => new()
    {
        ValidIssuer = options.Issuer,
        ValidAudience = audience,
        IssuerSigningKey = SigningKey(options),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        LifetimeValidator = (_, expires, _, _) => expires is { } end && end > clock.GetUtcNow().UtcDateTime
    };

    private static SymmetricSecurityKey SigningKey(SecurityOptions options) => new(Convert.FromBase64String(options.JwtSigningKey));

    private string Create(string audience, DateTime expires, User user, params Claim[] claims) => _handler.CreateToken(new SecurityTokenDescriptor
    {
        Issuer = _options.Issuer,
        Audience = audience,
        IssuedAt = clock.GetUtcNow().UtcDateTime,
        NotBefore = clock.GetUtcNow().UtcDateTime,
        Expires = expires,
        Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()), .. claims]),
        SigningCredentials = new SigningCredentials(SigningKey(_options), SecurityAlgorithms.HmacSha256)
    });
}
