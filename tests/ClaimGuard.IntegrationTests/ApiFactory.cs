using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimGuard.Api.Data;
using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimGuard.IntegrationTests;

/// <summary>
/// Boots the real API in memory against the shared PostgreSQL container. The "Testing" environment
/// applies migrations on startup but doesn't seed, so each test creates exactly the data it needs.
/// Each test gets a fresh factory, with its own random JWT signing key and rate-limit counters.
/// </summary>
public sealed class ApiFactory(string connectionString, int permitLimit = 1000, int authPermitLimit = 1000)
    : WebApplicationFactory<Program>
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Random per factory, so tests can also forge tokens with the right key on purpose.</summary>
    public string SigningKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:ClaimGuard", connectionString);
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("RateLimiting:PermitLimit", permitLimit.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:AuthPermitLimit", authPermitLimit.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:WindowSeconds", "60");
    }

    /// <summary>A client that sends a valid token for <paramref name="user"/>, minted by the API's own token service.</summary>
    public HttpClient CreateClientFor(UserAccount user)
    {
        var token = Services.GetRequiredService<JwtTokenService>().CreateToken(user);
        return CreateClientWithToken(token.AccessToken);
    }

    /// <summary>A client that sends an arbitrary bearer token, e.g. a forged or expired one.</summary>
    public HttpClient CreateClientWithToken(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Runs code against the database directly, e.g. to arrange test data or check the audit log.</summary>
    public async Task<T> WithDbAsync<T>(Func<ClaimGuardDbContext, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimGuardDbContext>();
        return await action(db);
    }

    /// <summary>Resolves a service from the running app, e.g. the password hasher.</summary>
    public T GetService<T>() where T : notnull => Services.GetRequiredService<T>();
}
