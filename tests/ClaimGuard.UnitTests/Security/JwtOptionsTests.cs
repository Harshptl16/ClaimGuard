using System.Security.Cryptography;
using ClaimGuard.Api.Security;

namespace ClaimGuard.UnitTests.Security;

public class JwtOptionsTests
{
    [Fact]
    public void A_256_bit_base64_key_is_accepted()
    {
        var options = new JwtOptions { SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) };

        Assert.Equal(32, options.CreateSigningKey().Key.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_key_stops_the_app_at_startup(string key)
    {
        var options = new JwtOptions { SigningKey = key };

        var error = Assert.Throws<InvalidOperationException>(() => options.CreateSigningKey());
        Assert.Contains("missing", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_key_shorter_than_256_bits_is_rejected()
    {
        var options = new JwtOptions { SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(31)) };

        var error = Assert.Throws<InvalidOperationException>(() => options.CreateSigningKey());
        Assert.Contains("32 bytes", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_key_that_is_not_base64_is_rejected()
    {
        var options = new JwtOptions { SigningKey = "this is a plain-text password, not a key!" };

        Assert.Throws<InvalidOperationException>(() => options.CreateSigningKey());
    }

    [Fact]
    public void Access_tokens_default_to_15_minutes()
    {
        Assert.Equal(15, new JwtOptions().AccessTokenMinutes);
    }
}
