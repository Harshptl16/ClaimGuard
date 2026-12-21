using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimGuard.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimGuard.IntegrationTests;

/// <summary>
/// Boots the real API in memory against the shared PostgreSQL container. The "Testing" environment
/// applies migrations on startup but doesn't seed, so each test creates exactly the data it needs.
/// Each test gets a fresh factory so rate-limit counters don't leak between tests.
/// </summary>
public sealed class ApiFactory(string connectionString, int permitLimit = 1000) : WebApplicationFactory<Program>
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:ClaimGuard", connectionString);
        builder.UseSetting("RateLimiting:PermitLimit", permitLimit.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:WindowSeconds", "60");
    }

    /// <summary>Runs code against the database directly, e.g. to arrange test data or check the audit log.</summary>
    public async Task<T> WithDbAsync<T>(Func<ClaimGuardDbContext, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimGuardDbContext>();
        return await action(db);
    }
}
