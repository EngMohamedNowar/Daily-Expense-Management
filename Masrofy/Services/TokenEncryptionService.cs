using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;

namespace Masrofy.Services;

public sealed class TokenEncryptionService
{
    private readonly byte[] _key;

    public TokenEncryptionService(IConfiguration cfg)
    {
        var base64Key = cfg["TOKEN_ENCRYPTION_KEY"] ?? cfg["TokenEncryption:Key"];
        if (string.IsNullOrWhiteSpace(base64Key))
            throw new InvalidOperationException("TOKEN_ENCRYPTION_KEY is not configured. Generate a 32-byte base64 key.");

        _key = Convert.FromBase64String(base64Key);
        if (_key.Length != 32)
            throw new InvalidOperationException("TOKEN_ENCRYPTION_KEY must be 32 bytes (256 bits) base64-encoded.");
    }

    public string Encrypt(string plaintext)
    {
        if (string.IsNullOrEmpty(plaintext)) return "";

        var nonce = RandomNumberGenerator.GetBytes(12); // 96-bit nonce for GCM
        var plaintextBytes = System.Text.Encoding.UTF8.GetBytes(plaintext);
        var ciphertext = new byte[plaintextBytes.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(_key, 16); // 16-byte tag
        aes.Encrypt(nonce, plaintextBytes, ciphertext, tag);

        // Combine: nonce (12) + ciphertext + tag
        var combined = new byte[12 + ciphertext.Length + tag.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, 12);
        Buffer.BlockCopy(ciphertext, 0, combined, 12, ciphertext.Length);
        Buffer.BlockCopy(tag, 0, combined, 12 + ciphertext.Length, tag.Length);

        return Convert.ToBase64String(combined);
    }

    public string Decrypt(string ciphertextBase64)
    {
        if (string.IsNullOrEmpty(ciphertextBase64)) return "";

        var combined = Convert.FromBase64String(ciphertextBase64);
        if (combined.Length < 12 + 16) // nonce + tag
            throw new CryptographicException("Invalid ciphertext format.");

        var nonce = combined.AsSpan(0, 12).ToArray();
        var ciphertextLength = combined.Length - 12 - 16;
        var ciphertext = combined.AsSpan(12, ciphertextLength).ToArray();
        var tag = combined.AsSpan(12 + ciphertextLength, 16).ToArray();
        var plaintext = new byte[ciphertextLength];

        using var aes = new AesGcm(_key, 16);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);

        return System.Text.Encoding.UTF8.GetString(plaintext);
    }
}