using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Dtos;
using ClaimGuard.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ClaimGuard.IntegrationTests.Security;

/// <summary>Sign-in, lockout and brute-force protection (OWASP API2: broken authentication).</summary>
[Collection(SharedDatabase.Name)]
public class AuthenticationTests(PostgresFixture db)
{
    private const string TokenUrl = "/api/v1/auth/token";

    [Fact]
    public async Task Valid_credentials_return_a_15_minute_bearer_token()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);

        var response = await factory.CreateClient().PostAsJsonAsync(TokenUrl, new { email = customer.User.Email, password = customer.Password });
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(ApiFactory.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(token);
        Assert.Equal("Bearer", token.TokenType);
        Assert.Equal(15 * 60, token.ExpiresIn);
        Assert.Equal(3, token.AccessToken.Split('.').Length); // header.payload.signature
    }

    [Fact]
    public async Task The_token_can_be_used_to_call_the_api()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var login = await factory.CreateClient().PostAsJsonAsync(TokenUrl, new { email = customer.User.Email, password = customer.Password });
        var token = (await login.Content.ReadFromJsonAsync<TokenResponse>(ApiFactory.Json))!;

        var response = await factory.CreateClientWithToken(token.AccessToken).GetAsync($"/api/v1/policies/{customer.Policy.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task The_token_carries_ids_and_role_but_no_personal_data()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var login = await factory.CreateClient().PostAsJsonAsync(TokenUrl, new { email = customer.User.Email, password = customer.Password });
        var token = (await login.Content.ReadFromJsonAsync<TokenResponse>(ApiFactory.Json))!;

        using var payload = DecodePayload(token.AccessToken);
        var root = payload.RootElement;

        Assert.Equal(customer.User.Id.ToString(), root.GetProperty("sub").GetString());
        Assert.Equal("Customer", root.GetProperty("role").GetString());
        Assert.Equal(customer.Policy.PolicyholderId.ToString(), root.GetProperty("policyholder_id").GetString());
        Assert.DoesNotContain("@", payload.RootElement.GetRawText(), StringComparison.Ordinal); // no email anywhere
    }

    [Fact]
    public async Task Email_is_case_insensitive()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);

        var response = await factory.CreateClient().PostAsJsonAsync(TokenUrl,
            new { email = "  " + customer.User.Email.ToUpperInvariant() + " ", password = customer.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_return_identical_401s()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClient();

        var wrongPassword = await client.PostAsJsonAsync(TokenUrl, new { email = customer.User.Email, password = TestData.NewPassword() });
        var unknownEmail = await client.PostAsJsonAsync(TokenUrl, new { email = $"nobody-{Guid.NewGuid():N}@example.com", password = "whatever" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await TitleOf(wrongPassword), await TitleOf(unknownEmail)); // no user enumeration
        Assert.Equal(AuthService.GenericFailure, await TitleOf(wrongPassword));
    }

    [Fact]
    public async Task Five_failures_lock_the_account_even_against_the_right_password()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClient();

        for (var i = 0; i < AuthService.MaxFailedAttempts; i++)
        {
            await client.PostAsJsonAsync(TokenUrl, new { email = customer.User.Email, password = $"wrong-{i}" });
        }

        var withRightPassword = await client.PostAsJsonAsync(TokenUrl, new { email = customer.User.Email, password = customer.Password });

        Assert.Equal(HttpStatusCode.Unauthorized, withRightPassword.StatusCode);
        Assert.Equal(AuthService.GenericFailure, await TitleOf(withRightPassword)); // doesn't reveal the lockout

        var account = await factory.WithDbAsync(ctx => ctx.Users.AsNoTracking().SingleAsync(u => u.Id == customer.User.Id));
        Assert.NotNull(account.LockoutEndsAt);
        Assert.True(account.LockoutEndsAt > DateTimeOffset.UtcNow.AddMinutes(14));

        var actions = await factory.WithDbAsync(ctx => ctx.AuditLog
            .Where(a => a.EntityId == customer.User.Id)
            .OrderBy(a => a.Id)
            .Select(a => a.Action)
            .ToListAsync());
        Assert.Equal(new[] { "LoginFailed", "LoginFailed", "LoginFailed", "LoginFailed", "AccountLocked", "LoginRejectedLocked" }, actions);
    }

    [Fact]
    public async Task A_successful_sign_in_resets_the_failure_count()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClient();

        for (var i = 0; i < AuthService.MaxFailedAttempts - 1; i++)
        {
            await client.PostAsJsonAsync(TokenUrl, new { email = customer.User.Email, password = $"wrong-{i}" });
        }

        var success = await client.PostAsJsonAsync(TokenUrl, new { email = customer.User.Email, password = customer.Password });
        var account = await factory.WithDbAsync(ctx => ctx.Users.AsNoTracking().SingleAsync(u => u.Id == customer.User.Id));

        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        Assert.Equal(0, account.FailedLoginCount);
        Assert.Null(account.LockoutEndsAt);
    }

    [Fact]
    public async Task Sign_in_has_its_own_stricter_rate_limit() // OWASP API4 + API2
    {
        const int authLimit = 3;
        await using var factory = new ApiFactory(db.ConnectionString, authPermitLimit: authLimit);
        var client = factory.CreateClient();

        for (var i = 0; i < authLimit; i++)
        {
            await client.PostAsJsonAsync(TokenUrl, new { email = "guess@example.com", password = $"guess-{i}" });
        }

        var rejected = await client.PostAsJsonAsync(TokenUrl, new { email = "guess@example.com", password = "one-more" });

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.True(rejected.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task An_oversized_password_is_rejected_before_hashing() // OWASP API4
    {
        await using var factory = new ApiFactory(db.ConnectionString);

        var response = await factory.CreateClient().PostAsJsonAsync(TokenUrl,
            new { email = "someone@example.com", password = new string('p', 100_000) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Seeded_style_staff_accounts_can_sign_in()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var adjuster = await TestData.CreateStaffAsync(factory, UserRole.Adjuster);

        var response = await factory.CreateClient().PostAsJsonAsync(TokenUrl, new { email = adjuster.User.Email, password = adjuster.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<string?> TitleOf(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("title").GetString();
    }

    private static JsonDocument DecodePayload(string jwt)
    {
        var payload = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        return JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
    }
}
