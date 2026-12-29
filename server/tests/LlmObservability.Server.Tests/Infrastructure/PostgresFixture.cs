using LlmObservability.Server.ApiKeys;
using LlmObservability.Server.Data;
using LlmObservability.Server.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(LlmObservability.Server.Tests.Infrastructure.PostgresFixture))]

namespace LlmObservability.Server.Tests.Infrastructure;

/// <summary>
/// Starts ONE real PostgreSQL container for the whole test assembly (same image as deploy/docker-compose.yml).
/// Each test gets its own empty database inside it, so tests stay isolated.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18-alpine").Build();

    public ValueTask InitializeAsync() => new(_container.StartAsync());

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    /// <summary>Connection string to a new, uniquely named database (created on first migration).</summary>
    public string CreateDatabaseConnectionString()
    {
        var builder = new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = $"test_{Guid.NewGuid():N}",
            // Every test has its own database, so its pool is never reused: idle connections would only pile up
            // until PostgreSQL refuses new ones ("53300: sorry, too many clients already", max_connections = 100).
            Pooling = false,
        };
        return builder.ConnectionString;
    }

    /// <summary>Creates a new database with all migrations applied and returns its connection string.</summary>
    public async Task<string> CreateMigratedDatabaseAsync(CancellationToken ct)
    {
        var connectionString = CreateDatabaseConnectionString();
        await using var db = CreateContext(connectionString);
        await db.Database.MigrateAsync(ct);
        return connectionString;
    }

    /// <summary>Migrated database with one project and one API key (the plain key is returned for requests).</summary>
    internal async Task<(string ConnectionString, CreatedApiKey ApiKey)> CreateDatabaseWithApiKeyAsync(CancellationToken ct)
    {
        var connectionString = await CreateMigratedDatabaseAsync(ct);
        await using var db = CreateContext(connectionString);
        var project = new Project { Name = "demo" };
        db.Projects.Add(project);
        await db.SaveChangesAsync(ct);
        var created = await new ApiKeyService(db, TimeProvider.System).CreateAsync(project.Id, "backend", ct);
        return (connectionString, created);
    }

    /// <summary>Creates a DbContext configured exactly like the server (shared <c>UseAppDatabase</c>).</summary>
    public static AppDbContext CreateContext(string connectionString)
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>();
        builder.UseAppDatabase(connectionString);
        return new AppDbContext(builder.Options);
    }
}
