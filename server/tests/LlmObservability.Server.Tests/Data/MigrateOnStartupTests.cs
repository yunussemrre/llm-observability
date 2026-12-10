using LlmObservability.Server.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LlmObservability.Server.Tests.Data;

public sealed class MigrateOnStartupTests(PostgresFixture postgres)
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Startup_applies_all_migrations_when_enabled()
    {
        var connectionString = postgres.CreateDatabaseConnectionString();

        await using (var factory = new ServerFactory(connectionString, migrateOnStartup: true))
        {
            _ = factory.Server; // starts the app; migration runs before it accepts requests
        }

        await using var db = PostgresFixture.CreateContext(connectionString);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync(Ct));
        Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync(Ct));
    }

    [Fact]
    public async Task Startup_does_not_touch_the_database_when_disabled()
    {
        var connectionString = postgres.CreateDatabaseConnectionString();

        await using (var factory = new ServerFactory(connectionString, migrateOnStartup: false))
        {
            _ = factory.Server;
        }

        // MigrateAsync would have created the database, so it must not exist.
        Assert.False(await DatabaseExistsAsync(connectionString));
    }

    private async Task<bool> DatabaseExistsAsync(string connectionString)
    {
        var target = new NpgsqlConnectionStringBuilder(connectionString);
        var maintenance = new NpgsqlConnectionStringBuilder(connectionString) { Database = "postgres" };

        await using var connection = new NpgsqlConnection(maintenance.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @name", connection);
        command.Parameters.AddWithValue("name", target.Database!);
        return await command.ExecuteScalarAsync(Ct) is not null;
    }
}
