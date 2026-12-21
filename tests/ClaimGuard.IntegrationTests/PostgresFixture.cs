using Testcontainers.PostgreSql;

namespace ClaimGuard.IntegrationTests;

/// <summary>
/// One real PostgreSQL container shared by every integration test (started once per test run).
/// Same major version as docker-compose.yml, so tests hit the same engine as local development.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string ConnectionString => _container.GetConnectionString();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

[CollectionDefinition(Name)]
public sealed class SharedDatabase : ICollectionFixture<PostgresFixture>
{
    public const string Name = "shared-database";
}
