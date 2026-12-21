using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ClaimGuard.Api.Data;

/// <summary>
/// Used only by the `dotnet ef` tool to create migrations. Creating a migration never connects
/// to the database, so the placeholder connection string holds no real credentials.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ClaimGuardDbContext>
{
    public ClaimGuardDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ClaimGuardDbContext>()
            .UseNpgsql("Host=localhost;Database=claimguard_design")
            .Options;

        return new ClaimGuardDbContext(options);
    }
}
