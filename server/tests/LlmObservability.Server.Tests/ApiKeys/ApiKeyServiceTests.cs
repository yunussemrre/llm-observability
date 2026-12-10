using LlmObservability.Server.ApiKeys;
using LlmObservability.Server.Domain;
using LlmObservability.Server.Tests.Infrastructure;
using Npgsql;

namespace LlmObservability.Server.Tests.ApiKeys;

public sealed class ApiKeyServiceTests(PostgresFixture postgres)
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Created_key_is_never_stored_in_plain_text()
    {
        var (connectionString, projectId) = await CreateDatabaseWithProjectAsync();

        CreatedApiKey created;
        await using (var db = PostgresFixture.CreateContext(connectionString))
        {
            created = await new ApiKeyService(db, TimeProvider.System).CreateAsync(projectId, "backend", Ct);
        }

        // Read the raw row as JSON text: neither the full key nor its secret part may appear anywhere.
        var rawRow = await QuerySingleStringAsync(connectionString, "SELECT row_to_json(k)::text FROM api_keys k");
        var secretPart = created.PlainKey[ServerConstants.ApiKeyPrefix.Length..];
        Assert.DoesNotContain(created.PlainKey, rawRow, StringComparison.Ordinal);
        Assert.DoesNotContain(secretPart, rawRow, StringComparison.Ordinal);
        Assert.Contains(ApiKeyGenerator.Hash(created.PlainKey), rawRow, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FindActive_returns_the_key_for_the_right_plain_key()
    {
        var (connectionString, projectId) = await CreateDatabaseWithProjectAsync();
        await using var db = PostgresFixture.CreateContext(connectionString);
        var service = new ApiKeyService(db, TimeProvider.System);
        var created = await service.CreateAsync(projectId, "backend", Ct);

        var found = await service.FindActiveAsync(created.PlainKey, Ct);

        Assert.NotNull(found);
        Assert.Equal(created.ApiKey.Id, found.Id);
        Assert.Equal(projectId, found.ProjectId);
    }

    [Fact]
    public async Task FindActive_returns_null_for_unknown_or_malformed_keys()
    {
        var (connectionString, projectId) = await CreateDatabaseWithProjectAsync();
        await using var db = PostgresFixture.CreateContext(connectionString);
        var service = new ApiKeyService(db, TimeProvider.System);
        await service.CreateAsync(projectId, "backend", Ct);

        Assert.Null(await service.FindActiveAsync(ApiKeyGenerator.Generate().PlainKey, Ct)); // valid format, unknown
        Assert.Null(await service.FindActiveAsync("not-a-key", Ct));
        Assert.Null(await service.FindActiveAsync(null, Ct));
    }

    [Fact]
    public async Task Revoked_key_is_no_longer_found_and_keeps_its_first_revocation_time()
    {
        var (connectionString, projectId) = await CreateDatabaseWithProjectAsync();
        var firstRevoke = new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);
        var clock = new FixedTimeProvider(firstRevoke);
        await using var db = PostgresFixture.CreateContext(connectionString);
        var service = new ApiKeyService(db, clock);
        var created = await service.CreateAsync(projectId, "backend", Ct);

        Assert.True(await service.RevokeAsync(created.ApiKey.Id, Ct));
        clock.Now = firstRevoke.AddHours(1);
        Assert.True(await service.RevokeAsync(created.ApiKey.Id, Ct));

        Assert.Null(await service.FindActiveAsync(created.PlainKey, Ct));

        // Fresh context: read what is really in the database, not EF's in-memory copy.
        await using var verifyDb = PostgresFixture.CreateContext(connectionString);
        var stored = await verifyDb.ApiKeys.FindAsync([created.ApiKey.Id], Ct);
        Assert.Equal(firstRevoke.UtcDateTime, stored!.RevokedAt);
    }

    [Fact]
    public async Task Revoke_returns_false_for_unknown_key()
    {
        var (connectionString, _) = await CreateDatabaseWithProjectAsync();
        await using var db = PostgresFixture.CreateContext(connectionString);

        Assert.False(await new ApiKeyService(db, TimeProvider.System).RevokeAsync(Guid.CreateVersion7(), Ct));
    }

    private async Task<(string ConnectionString, Guid ProjectId)> CreateDatabaseWithProjectAsync()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);
        var project = new Project { Name = "demo" };
        await using var db = PostgresFixture.CreateContext(connectionString);
        db.Projects.Add(project);
        await db.SaveChangesAsync(Ct);
        return (connectionString, project.Id);
    }

    private async Task<string> QuerySingleStringAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        return (string)(await command.ExecuteScalarAsync(Ct))!;
    }

    /// <summary>A clock the test controls (the real one can't be used to check exact times).</summary>
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
