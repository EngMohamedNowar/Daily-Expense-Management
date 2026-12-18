using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;

namespace Masrofy.Services;

public sealed class TokenEncryptionService
{
    private readonly byte[]? _key;
    private readonly string? _configurationError;
    private readonly Exception? _configurationInner;

    public TokenEncryptionService(IConfiguration cfg)
    {
        var base64Key = cfg["TOKEN_ENCRYPTION_KEY"];
        if (string.IsNullOrWhiteSpace(base64Key))
            base64Key = cfg["TokenEncryption:Key"];

        byte[]? key = null;
        string? error = null;
        Exception? inner = null;
        if (string.IsNullOrWhiteSpace(base64Key))
            error = "TOKEN_ENCRYPTION_KEY is not configured. Generate a 32-byte Base64 key before connecting or using Gmail accounts.";
        else
        {
            try
            {
                key = Convert.FromBase64String(base64Key);
                if (key.Length != 32)
                {
                    error = "TOKEN_ENCRYPTION_KEY must decode to exactly 32 bytes (256 bits). Generate a new 32-byte Base64 key.";
                    key = null;
                }
            }
            catch (FormatException ex)
            {
                error = "TOKEN_ENCRYPTION_KEY must be valid Base64 representing exactly 32 bytes. " +
                    "Set it through user secrets or the TOKEN_ENCRYPTION_KEY environment variable.";
                inner = ex;
            }
        }

        _key = key;
        _configurationError = error;
        _configurationInner = inner;
    }

    public string Encrypt(string plaintext)
    {
        if (string.IsNullOrEmpty(plaintext)) return "";

        var nonce = RandomNumberGenerator.GetBytes(12); // 96-bit nonce for GCM
        var plaintextBytes = System.Text.Encoding.UTF8.GetBytes(plaintext);
        var ciphertext = new byte[plaintextBytes.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(GetKey(), 16); // 16-byte tag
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

        using var aes = new AesGcm(GetKey(), 16);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);

        return System.Text.Encoding.UTF8.GetString(plaintext);
    }

    private byte[] GetKey() => _key ?? throw new InvalidOperationException(
        _configurationError ?? "TOKEN_ENCRYPTION_KEY is invalid.", _configurationInner);
}
