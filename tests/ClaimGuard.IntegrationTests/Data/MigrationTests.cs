using Microsoft.EntityFrameworkCore;

namespace ClaimGuard.IntegrationTests.Data;

[Collection(SharedDatabase.Name)]
public class MigrationTests(PostgresFixture db)
{
    [Fact]
    public async Task The_entity_model_has_no_changes_missing_from_the_migrations()
    {
        // Fails if someone changes an entity or the DbContext without running
        // `dotnet ef migrations add`, so the schema in Git always matches the code.
        await using var factory = new ApiFactory(db.ConnectionString);

        var pending = await factory.WithDbAsync(ctx => Task.FromResult(ctx.Database.HasPendingModelChanges()));

        Assert.False(pending, "Run: dotnet ef migrations add <Name> --project src/ClaimGuard.Api --output-dir Data/Migrations");
    }

    [Fact]
    public async Task Every_migration_has_been_applied_to_the_test_database()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        _ = factory.CreateClient(); // starting the app applies migrations in the Testing environment

        var pending = await factory.WithDbAsync(ctx => ctx.Database.GetPendingMigrationsAsync());

        Assert.Empty(pending);
    }
}
