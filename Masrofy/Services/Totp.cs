using System.Security.Cryptography;
using System.Text;

namespace Masrofy.Services;

public static class Totp
{
    private const string B32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string GenerateSecret(int bytes = 20) => Base32Encode(RandomNumberGenerator.GetBytes(bytes));

    public static string OtpAuthUri(string secret, string account, string issuer = "Masrofy") =>
        $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(account)}" +
        $"?secret={secret}&issuer={Uri.EscapeDataString(issuer)}&algorithm=SHA1&digits=6&period=30";

    public static bool Verify(string? secret, string? code, int window = 2) =>
        VerifyAt(secret, code, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), window);

    public static bool VerifyAt(string? secret, string? code, long unixSeconds, int window = 1)
    {
        if (string.IsNullOrWhiteSpace(secret)) return false;
        code = (code ?? "").Trim();
        if (code.Length != 6 || !code.All(char.IsDigit)) return false;
        byte[] key;
        try { key = Base32Decode(secret); }
        catch { return false; }
        if (key.Length == 0) return false;

        var counter = unixSeconds / 30;
        var expectedBytes = Encoding.ASCII.GetBytes(code);
        for (var i = -window; i <= window; i++)
        {
            var expected = Compute(key, counter + i);
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), expectedBytes))
                return true;
        }
        return false;
    }

    public static string CurrentCode(string secret) =>
        CodeAt(secret, DateTimeOffset.UtcNow.ToUnixTimeSeconds());

    public static string CodeAt(string secret, long unixSeconds) =>
        Compute(Base32Decode(secret), unixSeconds / 30);

    private static string Compute(byte[] key, long counter)
    {
        var buf = new byte[8];
        for (var i = 7; i >= 0; i--) { buf[i] = (byte)(counter & 0xff); counter >>= 8; }
        using var hmac = new HMACSHA1(key);
        var hash = hmac.ComputeHash(buf);
        var offset = hash[^1] & 0x0f;
        var value = ((hash[offset] & 0x7f) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (value % 1_000_000).ToString("D6");
    }

    private static string Base32Encode(byte[] data)
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        var buffer = 0;
        var bitsLeft = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                sb.Append(B32[(buffer >> (bitsLeft - 5)) & 0x1f]);
                bitsLeft -= 5;
            }
        }
        if (bitsLeft > 0) sb.Append(B32[(buffer << (5 - bitsLeft)) & 0x1f]);
        return sb.ToString();
    }

    private static byte[] Base32Decode(string s)
    {
        s = s.Trim().TrimEnd('=').Replace(" ", "").Replace("-", "").ToUpperInvariant();
        var output = new byte[s.Length * 5 / 8];
        var buffer = 0;
        var bitsLeft = 0;
        var index = 0;
        foreach (var c in s)
        {
            var val = B32.IndexOf(c);
            if (val < 0) throw new FormatException("invalid base32");
            buffer = (buffer << 5) | val;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                output[index++] = (byte)((buffer >> (bitsLeft - 8)) & 0xff);
                bitsLeft -= 8;
            }
        }
        return index == output.Length ? output : output[..index];
    }
}
