using System.Security.Cryptography;
using System.Text;
using GradeX.Application.Common;
using GradeX.Application.Security;
using Microsoft.Extensions.Options;

namespace GradeX.Infrastructure.Security;

/// <summary>AES-256-GCM. Layout: nonce (12) + tag (16) + ciphertext, base64 encoded.</summary>
public sealed class SecretProtector(IOptions<SecurityOptions> options) : ISecretProtector
{
    private const int NonceSize = 12, TagSize = 16;
    private readonly byte[] _key = Convert.FromBase64String(options.Value.EncryptionKey);

    public string Protect(string plaintext)
    {
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var output = new byte[NonceSize + TagSize + plain.Length];
        var nonce = output.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plain, output.AsSpan(NonceSize + TagSize), output.AsSpan(NonceSize, TagSize));
        return Convert.ToBase64String(output);
    }

    public string Unprotect(string protectedText)
    {
        var input = Convert.FromBase64String(protectedText).AsSpan();
        var plain = new byte[input.Length - NonceSize - TagSize];
        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(input[..NonceSize], input[(NonceSize + TagSize)..], input.Slice(NonceSize, TagSize), plain);
        return Encoding.UTF8.GetString(plain);
    }
}
