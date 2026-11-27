using Masrofy.Services;

namespace Masrofy.Tests;

public class TotpTests
{
    // RFC 6238 Appendix B, SHA-1, ASCII seed "12345678901234567890"
    private const string RfcSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1111111111, "050471")]
    [InlineData(1234567890, "005924")]
    [InlineData(2000000000, "279037")]
    [InlineData(20000000000, "353130")]
    public void CodeAt_MatchesRfc6238Vectors(long seconds, string expected) =>
        Assert.Equal(expected, Totp.CodeAt(RfcSecret, seconds));

    [Fact]
    public void VerifyAt_AcceptsAdjacentWindowsOnly()
    {
        const long t = 59;
        var code = Totp.CodeAt(RfcSecret, t);

        Assert.True(Totp.VerifyAt(RfcSecret, code, t, window: 1));
        Assert.True(Totp.VerifyAt(RfcSecret, code, t + 30, window: 1));
        Assert.True(Totp.VerifyAt(RfcSecret, code, t - 30, window: 1));

        Assert.False(Totp.VerifyAt(RfcSecret, code, t + 60, window: 1));
        Assert.False(Totp.VerifyAt(RfcSecret, code, t - 90, window: 1));
    }

    [Fact]
    public void VerifyAt_RejectsWrongCodeAndBadSecrets()
    {
        const long t = 1_700_000_000;
        var code = Totp.CodeAt(RfcSecret, t);
        var wrong = code == "000000" ? "111111" : "000000";

        Assert.False(Totp.VerifyAt(RfcSecret, wrong, t));
        Assert.False(Totp.VerifyAt("not-base32!!", code, t));
        Assert.False(Totp.VerifyAt("", code, t));
        Assert.False(Totp.VerifyAt(RfcSecret, "12345", t));
        Assert.False(Totp.VerifyAt(RfcSecret, "12345a", t));
    }

    [Fact]
    public void GenerateSecret_ProducesDecodableBase32()
    {
        var secret = Totp.GenerateSecret();
        Assert.Equal(32, secret.Length);
        Assert.All(secret, c => Assert.Contains(c, "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567"));

        var code = Totp.CurrentCode(secret);
        Assert.Equal(6, code.Length);
        Assert.True(Totp.Verify(secret, code));
        Assert.False(Totp.Verify(Totp.GenerateSecret(), code));
    }

    [Fact]
    public void OtpAuthUri_CarriesSecretAndParameters()
    {
        var uri = Totp.OtpAuthUri(RfcSecret, "user@example.com");
        Assert.StartsWith("otpauth://totp/Masrofy:user%40example.com", uri);
        Assert.Contains($"secret={RfcSecret}", uri);
        Assert.Contains("digits=6", uri);
        Assert.Contains("period=30", uri);
        Assert.Contains("algorithm=SHA1", uri);
    }
}
