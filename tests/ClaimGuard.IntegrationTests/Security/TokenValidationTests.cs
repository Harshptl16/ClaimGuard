using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ClaimGuard.Api.Data.Entities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ClaimGuard.IntegrationTests.Security;

/// <summary>
/// Every way a token can be wrong must end in 401 (OWASP API2). Each test forges a token for a real
/// adjuster account and calls the adjuster-only queue, so a 200 would mean the forgery worked.
/// </summary>
[Collection(SharedDatabase.Name)]
public class TokenValidationTests(PostgresFixture db)
{
    private const string AdjusterOnlyUrl = "/api/v1/claims";

    [Fact]
    public async Task A_correctly_signed_token_is_accepted() // the control case for every test below
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var adjuster = await TestData.CreateStaffAsync(factory, UserRole.Adjuster);

        var token = Forge(adjuster.User, KeyOf(factory));

        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClientWithToken(token).GetAsync(AdjusterOnlyUrl)).StatusCode);
    }

    [Fact]
    public async Task No_token_returns_401_without_error_details()
    {
        await using var factory = new ApiFactory(db.ConnectionString);

        var response = await factory.CreateClient().GetAsync(AdjusterOnlyUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", string.Join(",", response.Headers.WwwAuthenticate.Select(h => h.ToString())));
    }

    [Fact]
    public async Task An_expired_token_returns_401()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var adjuster = await TestData.CreateStaffAsync(factory, UserRole.Adjuster);
        var now = DateTime.UtcNow;

        // Expired 5 minutes ago: well past the 30-second clock skew allowance.
        var token = Forge(adjuster.User, KeyOf(factory), issuedAt: now.AddMinutes(-20), expires: now.AddMinutes(-5));

        await AssertRejectedAsync(factory, token);
    }

    [Fact]
    public async Task A_token_without_an_expiry_returns_401()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var adjuster = await TestData.CreateStaffAsync(factory, UserRole.Adjuster);

        var token = Forge(adjuster.User, KeyOf(factory), omitExpiry: true);

        await AssertRejectedAsync(factory, token);
    }

    [Fact]
    public async Task A_token_signed_with_a_different_key_returns_401()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var adjuster = await TestData.CreateStaffAsync(factory, UserRole.Adjuster);

        var token = Forge(adjuster.User, new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32)));

        await AssertRejectedAsync(factory, token);
    }

    [Fact]
    public async Task A_token_from_another_issuer_or_for_another_audience_returns_401()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var adjuster = await TestData.CreateStaffAsync(factory, UserRole.Adjuster);

        await AssertRejectedAsync(factory, Forge(adjuster.User, KeyOf(factory), issuer: "evil-issuer"));
        await AssertRejectedAsync(factory, Forge(adjuster.User, KeyOf(factory), audience: "some-other-app"));
    }

    [Fact]
    public async Task A_customer_token_edited_to_say_Adjuster_returns_401()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var genuine = Forge(customer.User, KeyOf(factory));

        // Privilege escalation attempt: change the role in the payload, keep the original signature.
        var parts = genuine.Split('.');
        var payload = Base64UrlDecode(parts[1]).Replace("\"role\":\"Customer\"", "\"role\":\"Adjuster\"", StringComparison.Ordinal);
        Assert.Contains("\"role\":\"Adjuster\"", payload, StringComparison.Ordinal); // the edit really happened
        var tampered = $"{parts[0]}.{Base64UrlEncode(payload)}.{parts[2]}";

        await AssertRejectedAsync(factory, tampered);
    }

    [Fact]
    public async Task An_unsigned_alg_none_token_returns_401()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var adjuster = await TestData.CreateStaffAsync(factory, UserRole.Adjuster);
        var exp = DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds();

        // The classic attack: declare "no algorithm" and send no signature at all.
        var header = Base64UrlEncode("""{"alg":"none","typ":"JWT"}""");
        var payload = Base64UrlEncode(JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["sub"] = adjuster.User.Id.ToString(),
            ["role"] = "Adjuster",
            ["iss"] = "claimguard-api",
            ["aud"] = "claimguard-clients",
            ["exp"] = exp
        }));

        await AssertRejectedAsync(factory, $"{header}.{payload}.");
    }

    [Fact]
    public async Task A_valid_token_with_an_unknown_role_gets_403_not_access()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var adjuster = await TestData.CreateStaffAsync(factory, UserRole.Adjuster);

        var token = Forge(adjuster.User, KeyOf(factory), role: "SuperAdmin");
        var response = await factory.CreateClientWithToken(token).GetAsync(AdjusterOnlyUrl);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // --- helpers ------------------------------------------------------------

    private static async Task AssertRejectedAsync(ApiFactory factory, string token)
    {
        var response = await factory.CreateClientWithToken(token).GetAsync(AdjusterOnlyUrl);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static SymmetricSecurityKey KeyOf(ApiFactory factory) => new(Convert.FromBase64String(factory.SigningKey));

    private static string Forge(
        UserAccount user,
        SecurityKey key,
        string issuer = "claimguard-api",
        string audience = "claimguard-clients",
        string? role = null,
        DateTime? issuedAt = null,
        DateTime? expires = null,
        bool omitExpiry = false)
    {
        var now = issuedAt ?? DateTime.UtcNow;
        var claims = new List<System.Security.Claims.Claim>
        {
            new("sub", user.Id.ToString()),
            new("role", role ?? user.Role.ToString())
        };
        if (user.PolicyholderId is { } holderId)
        {
            claims.Add(new System.Security.Claims.Claim("policyholder_id", holderId.ToString()));
        }

        var handler = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = !omitExpiry };
        return handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = omitExpiry ? null : now,
            NotBefore = omitExpiry ? null : now,
            Expires = omitExpiry ? null : expires ?? now.AddMinutes(15),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        });
    }

    private static string Base64UrlEncode(string text) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Base64UrlDecode(string segment)
    {
        var base64 = segment.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');
        return Encoding.UTF8.GetString(Convert.FromBase64String(base64));
    }
}
