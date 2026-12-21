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
        }
    }
}
