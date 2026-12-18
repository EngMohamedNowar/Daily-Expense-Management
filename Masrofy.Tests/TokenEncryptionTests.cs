using Masrofy.Services;
using Microsoft.Extensions.Configuration;

namespace Masrofy.Tests;

public class TokenEncryptionTests
{
    private static string NewKey(int length = 32) =>
        Convert.ToBase64String(Enumerable.Range(0, length).Select(i => (byte)i).ToArray());

    private static IConfiguration Config(params KeyValuePair<string, string?>[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [Fact]
    public void InvalidBase64_HasActionableConfigurationError()
    {
        var service = new TokenEncryptionService(Config(
            new KeyValuePair<string, string?>("TOKEN_ENCRYPTION_KEY", "YOUR_TOKEN_ENCRYPTION_KEY")));
        var error = Assert.Throws<InvalidOperationException>(() => service.Encrypt("refresh-token"));

        Assert.Contains("valid Base64", error.Message);
        Assert.IsType<FormatException>(error.InnerException);
    }

    [Fact]
    public void BlankTopLevelKey_FallsBackToNestedKey()
    {
        var service = new TokenEncryptionService(Config(
            new("TOKEN_ENCRYPTION_KEY", ""),
            new("TokenEncryption:Key", NewKey())));

        Assert.Equal("refresh-token", service.Decrypt(service.Encrypt("refresh-token")));
    }

    [Fact]
    public void KeyMustDecodeToExactly32Bytes()
    {
        var service = new TokenEncryptionService(Config(
            new KeyValuePair<string, string?>("TOKEN_ENCRYPTION_KEY", NewKey(16))));
        var error = Assert.Throws<InvalidOperationException>(() => service.Encrypt("refresh-token"));

        Assert.Contains("exactly 32 bytes", error.Message);
    }

    [Fact]
    public void MissingKey_DoesNotBlockServiceConstruction()
    {
        var service = new TokenEncryptionService(Config());

        var error = Assert.Throws<InvalidOperationException>(() => service.Encrypt("refresh-token"));
        Assert.Contains("not configured", error.Message);
    }
}
