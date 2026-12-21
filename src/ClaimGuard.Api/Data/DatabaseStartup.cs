using ClaimGuard.Api.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClaimGuard.Api.Data;

public static class DatabaseStartup
{
    /// <summary>
    /// Applies pending migrations, and in Development also seeds synthetic data.
    /// Only runs in Development and Testing: in production, migrations are a reviewed pipeline step
    /// (see docs/adr/0003-data-model-decisions.md), so the app never needs schema-changing rights.
    /// </summary>
    public static async Task PrepareDatabaseAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var isDevelopment = app.Environment.IsDevelopment();
        if (!isDevelopment && !app.Environment.IsEnvironment("Testing"))
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimGuardDbContext>();
        await db.Database.MigrateAsync();

        if (isDevelopment)
        {
            var time = scope.ServiceProvider.GetRequiredService<TimeProvider>();
            await SeedData.SeedAsync(db, time);

            // Demo sign-in accounts get their password from configuration (user-secrets or .env),
            // never from source code. Without one, no accounts are created.
            var demoPassword = app.Configuration["Seed:DemoPassword"];
            if (demoPassword is { Length: >= SeedData.MinimumDemoPasswordLength })
            {
                var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<UserAccount>>();
                await SeedData.SeedUsersAsync(db, hasher, demoPassword, time);
            }
            else
            {
                StartupLog.DemoAccountsSkipped(app.Logger, SeedData.MinimumDemoPasswordLength);
            }
        }
    }
}

internal static partial class StartupLog
{
    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Demo accounts were not created: set Seed:DemoPassword (at least {MinLength} characters) to sign in locally.")]
    public static partial void DemoAccountsSkipped(ILogger logger, int minLength);
}
