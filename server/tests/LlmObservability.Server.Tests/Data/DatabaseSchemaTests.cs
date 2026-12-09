using System.Text.Json;
using LlmObservability.Server.Domain;
using LlmObservability.Server.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LlmObservability.Server.Tests.Data;

public sealed class DatabaseSchemaTests(PostgresFixture postgres)
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migrations_create_all_tables()
    {
        var connectionString = await CreateMigratedDatabaseAsync();

        var tables = await QueryStringsAsync(
            connectionString,
            "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public'");

        Assert.Superset(
            new HashSet<string> { "projects", "api_keys", "traces", "observations", "model_prices" },
            tables.ToHashSet());
    }

    [Fact]
    public async Task Migrations_create_expected_indexes()
    {
        var connectionString = await CreateMigratedDatabaseAsync();

        var indexes = await QueryStringsAsync(
            connectionString,
            "SELECT indexdef FROM pg_indexes WHERE schemaname = 'public'");

        Assert.Contains(indexes, i => i.Contains("ON public.traces USING btree (project_id, start_time DESC)", StringComparison.Ordinal));
        Assert.Contains(indexes, i => i.Contains("ON public.observations USING btree (trace_id)", StringComparison.Ordinal));
        Assert.Contains(indexes, i => i.Contains("ON public.observations USING btree (project_id, model, start_time)", StringComparison.Ordinal));
        Assert.Contains(indexes, i => i.Contains("ON public.observations USING btree (parent_observation_id)", StringComparison.Ordinal));
        Assert.Contains(indexes, i => i.StartsWith("CREATE UNIQUE INDEX", StringComparison.Ordinal)
            && i.Contains("ON public.api_keys USING btree (key_hash)", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Trace_and_observation_round_trip_with_json_and_array_columns()
    {
        var connectionString = await CreateMigratedDatabaseAsync();
        // Fixed time: Postgres stores microseconds, DateTime.UtcNow has finer ticks and wouldn't compare equal.
        var start = new DateTime(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc);
        var project = new Project { Name = "demo" };
        var trace = new Trace
        {
            Id = Guid.CreateVersion7(),
            ProjectId = project.Id,
            Name = "support-reply",
            StartTime = start,
            Tags = ["prod", "beta"],
            Metadata = """{"region":"eu"}""",
        };
        var observation = new Observation
        {
            Id = Guid.CreateVersion7(),
            TraceId = trace.Id,
            ProjectId = project.Id,
            Type = ObservationType.Generation,
            StartTime = start,
            Model = "gpt-4o-mini",
            Input = """[{"role":"user","content":"hi"}]""",
            InputTokens = 120,
            Cost = 0.00012345m,
            Status = ObservationStatus.Error,
            ErrorMessage = "timeout",
        };

        await using (var db = PostgresFixture.CreateContext(connectionString))
        {
            db.AddRange(project, trace, observation);
            await db.SaveChangesAsync(Ct);
        }

        // New context = real read from the database, not EF's in-memory change tracker.
        await using (var db = PostgresFixture.CreateContext(connectionString))
        {
            var saved = await db.Traces.Include(t => t.Observations).SingleAsync(t => t.Id == trace.Id, Ct);
            var savedObservation = Assert.Single(saved.Observations);

            Assert.Equal(start, saved.StartTime);
            Assert.Equal(["prod", "beta"], saved.Tags);
            AssertJsonEqual(trace.Metadata, saved.Metadata);
            AssertJsonEqual(observation.Input, savedObservation.Input);
            Assert.Equal(0.00012345m, savedObservation.Cost);
            Assert.Equal(ObservationType.Generation, savedObservation.Type);
            Assert.Equal(ObservationStatus.Error, savedObservation.Status);
        }
    }

    [Fact]
    public void Model_has_no_changes_missing_from_migrations()
    {
        // Fails when someone changes an entity but forgets `dotnet ef migrations add`. No database needed.
        using var db = PostgresFixture.CreateContext("Host=unused");

        Assert.False(db.Database.HasPendingModelChanges());
    }

    private async Task<string> CreateMigratedDatabaseAsync()
    {
        var connectionString = postgres.CreateDatabaseConnectionString();
        await using var db = PostgresFixture.CreateContext(connectionString);
        await db.Database.MigrateAsync(Ct);
        return connectionString;
    }

    private async Task<List<string>> QueryStringsAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(Ct);

        var values = new List<string>();
        while (await reader.ReadAsync(Ct))
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    // jsonb normalizes formatting (e.g. adds spaces), so compare JSON structure instead of raw text.
    private static void AssertJsonEqual(string? expected, string? actual)
    {
        Assert.NotNull(expected);
        Assert.NotNull(actual);
        using var expectedDoc = JsonDocument.Parse(expected);
        using var actualDoc = JsonDocument.Parse(actual);
        Assert.True(
            JsonElement.DeepEquals(expectedDoc.RootElement, actualDoc.RootElement),
            $"Expected JSON {expected} but got {actual}");
    }
}
