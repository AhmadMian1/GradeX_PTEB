using GradeX.Application.Common;
using OtpNet;
using QRCoder;

namespace GradeX.Infrastructure.Security;

/// <summary>RFC 6238 codes compatible with Google Authenticator: SHA-1, 6 digits, 30 seconds.</summary>
public sealed class TotpService(TimeProvider clock) : ITotpService
{
    private const string Issuer = "GradeX";

    public string GenerateSecret() => Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20)).TrimEnd('=');

    /// <summary>Rendered on the server, so the secret is never sent to a third-party QR service.</summary>
    public string BuildQrCodeDataUrl(string secret, string accountName)
    {
        var uri = new OtpUri(OtpType.Totp, secret, accountName, Issuer).ToString();
        using var data = QRCodeGenerator.GenerateQrCode(uri, QRCodeGenerator.ECCLevel.M);
        using var png = new PngByteQRCode(data);
        return "data:image/png;base64," + Convert.ToBase64String(png.GetGraphic(8));
    }

    public long? Verify(string secret, string code, long? lastUsedStep)
    {
        var totp = new Totp(Base32Encoding.ToBytes(secret));
        // One step either side tolerates phones whose clock is up to 30 seconds off.
        var ok = totp.VerifyTotp(clock.GetUtcNow().UtcDateTime, code, out var step, new VerificationWindow(previous: 1, future: 1));
        return ok && (lastUsedStep is null || step > lastUsedStep) ? step : null;
    }
}
