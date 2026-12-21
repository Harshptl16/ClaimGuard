using System.Security.Cryptography;
using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Security;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ClaimGuard.UnitTests.Security;

public class JwtTokenServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 15, 0, 0, TimeSpan.Zero);

    private static JwtTokenService CreateService() => new(
        new JwtOptions { SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) },
        new FixedTimeProvider(Now));

    private static UserAccount Customer() => new()
    {
        Id = Guid.NewGuid(),
        Email = "avery.sample@example.com",
        PasswordHash = "hash",
        Role = UserRole.Customer,
        PolicyholderId = Guid.NewGuid()
    };

    [Fact]
    public void Token_carries_subject_role_and_policyholder()
    {
        var user = Customer();

        var jwt = new JsonWebToken(CreateService().CreateToken(user).AccessToken);

        Assert.Equal(user.Id.ToString(), jwt.Subject);
        Assert.Equal("Customer", jwt.GetClaim("role").Value);
        Assert.Equal(user.PolicyholderId.ToString(), jwt.GetClaim("policyholder_id").Value);
    }

    [Fact]
    public void Token_never_contains_the_email()
    {
        var user = Customer();

        var jwt = new JsonWebToken(CreateService().CreateToken(user).AccessToken);

        Assert.DoesNotContain(jwt.Claims, c => c.Value.Contains('@', StringComparison.Ordinal));
    }

    [Fact]
    public void Token_expires_15_minutes_after_issue_and_is_signed_with_HS256()
    {
        var response = CreateService().CreateToken(Customer());
        var jwt = new JsonWebToken(response.AccessToken);

        Assert.Equal(900, response.ExpiresIn);
        Assert.Equal(Now.UtcDateTime.AddMinutes(15), jwt.ValidTo);
        Assert.Equal("HS256", jwt.Alg);
        Assert.Equal("claimguard-api", jwt.Issuer);
        Assert.Contains("claimguard-clients", jwt.Audiences);
    }

    [Fact]
    public void Staff_tokens_have_no_policyholder_claim()
    {
        var adjuster = new UserAccount { Id = Guid.NewGuid(), Email = "adjuster@example.com", PasswordHash = "hash", Role = UserRole.Adjuster };

        var jwt = new JsonWebToken(CreateService().CreateToken(adjuster).AccessToken);

        Assert.False(jwt.TryGetClaim("policyholder_id", out _));
    }

    [Fact]
    public void Every_token_has_a_unique_id()
    {
        var service = CreateService();
        var user = Customer();

        var first = new JsonWebToken(service.CreateToken(user).AccessToken);
        var second = new JsonWebToken(service.CreateToken(user).AccessToken);

        Assert.NotEqual(first.Id, second.Id);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
