using LlmObservability.Server.Data;
using LlmObservability.Server.Domain;
using LlmObservability.Server.Ingestion;
using LlmObservability.Server.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace LlmObservability.Server.Tests.Ingestion;

/// <summary>Runs <see cref="IngestionWriter"/> directly against a real Postgres database.</summary>
public sealed class IngestionWriterTests(PostgresFixture postgres)
{
    private static readonly DateTime Start = new(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc);

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Writing_the_same_items_twice_creates_no_duplicates()
    {
        var (connectionString, projectId, _) = await CreateDatabaseAsync();
        var trace = NewTrace(projectId);
        var items = new IngestionItem[]
        {
            new TraceIngestionItem(trace),
            new ObservationIngestionItem(NewObservation(projectId, trace.Id)),
        };

        await WriteAsync(connectionString, items);
        var second = await WriteAsync(connectionString, items);

        Assert.Equal(new IngestionWriteResult(2, 0), second);
        await using var db = PostgresFixture.CreateContext(connectionString);
        Assert.Equal(1, await db.Traces.CountAsync(Ct));
        Assert.Equal(1, await db.Observations.CountAsync(Ct));
    }

    [Fact]
    public async Task Observation_before_its_trace_creates_a_stub_that_the_trace_later_fills()
    {
        var (connectionString, projectId, _) = await CreateDatabaseAsync();
        var trace = NewTrace(projectId);

        await WriteAsync(connectionString, [new ObservationIngestionItem(NewObservation(projectId, trace.Id))]);
        await using (var db = PostgresFixture.CreateContext(connectionString))
        {
            var stub = await db.Traces.SingleAsync(Ct);
            Assert.Equal(trace.Id, stub.Id);
            Assert.Null(stub.Name);
        }

        await WriteAsync(connectionString, [new TraceIngestionItem(trace)]);
        await using (var db = PostgresFixture.CreateContext(connectionString))
        {
            var filled = await db.Traces.SingleAsync(Ct);
            Assert.Equal("support-reply", filled.Name);
            Assert.Equal(1, await db.Observations.CountAsync(o => o.TraceId == trace.Id, Ct));
        }
    }

    [Fact]
    public async Task Trace_id_of_another_project_is_skipped_and_left_unchanged()
    {
        var (connectionString, projectId, otherProjectId) = await CreateDatabaseAsync();
        var trace = NewTrace(projectId);
        await WriteAsync(connectionString, [new TraceIngestionItem(trace)]);

        var hijack = NewTrace(otherProjectId, trace.Id);
        hijack.Name = "hijacked";
        var result = await WriteAsync(connectionString, [new TraceIngestionItem(hijack)]);

        Assert.Equal(new IngestionWriteResult(0, 1), result);
        await using var db = PostgresFixture.CreateContext(connectionString);
        var stored = await db.Traces.SingleAsync(Ct);
        Assert.Equal(projectId, stored.ProjectId);
        Assert.Equal("support-reply", stored.Name);
    }

    [Fact]
    public async Task Observation_pointing_at_a_trace_of_another_project_is_skipped()
    {
        var (connectionString, projectId, otherProjectId) = await CreateDatabaseAsync();
        var trace = NewTrace(projectId);
        await WriteAsync(connectionString, [new TraceIngestionItem(trace)]);

        var result = await WriteAsync(
            connectionString, [new ObservationIngestionItem(NewObservation(otherProjectId, trace.Id))]);

        Assert.Equal(new IngestionWriteResult(0, 1), result);
        await using var db = PostgresFixture.CreateContext(connectionString);
        Assert.Equal(0, await db.Observations.CountAsync(Ct));
    }

    [Fact]
    public async Task Observation_id_of_another_project_is_skipped_and_left_unchanged()
    {
        var (connectionString, projectId, otherProjectId) = await CreateDatabaseAsync();
        var observation = NewObservation(projectId, Guid.CreateVersion7());
        await WriteAsync(connectionString, [new ObservationIngestionItem(observation)]);

        var hijack = NewObservation(otherProjectId, Guid.CreateVersion7(), observation.Id);
        hijack.Model = "hijacked";
        var result = await WriteAsync(connectionString, [new ObservationIngestionItem(hijack)]);

        Assert.Equal(new IngestionWriteResult(0, 1), result);
        await using var db = PostgresFixture.CreateContext(connectionString);
        var stored = await db.Observations.SingleAsync(Ct);
        Assert.Equal(projectId, stored.ProjectId);
        Assert.Equal("gpt-4o-mini", stored.Model);
    }

    [Fact]
    public async Task Json_and_enum_columns_round_trip()
    {
        var (connectionString, projectId, _) = await CreateDatabaseAsync();
        var observation = NewObservation(projectId, Guid.CreateVersion7());
        observation.Input = """[{"role":"user","content":"hi"}]""";
        observation.Status = ObservationStatus.Error;
        observation.ErrorMessage = "timeout";

        await WriteAsync(connectionString, [new ObservationIngestionItem(observation)]);

        await using var db = PostgresFixture.CreateContext(connectionString);
        var stored = await db.Observations.SingleAsync(Ct);
        Assert.Equal(ObservationType.Generation, stored.Type);
        Assert.Equal(ObservationStatus.Error, stored.Status);
        Assert.Contains("\"content\": \"hi\"", stored.Input, StringComparison.Ordinal);
    }

    internal static Trace NewTrace(Guid projectId, Guid? id = null) => new()
    {
        Id = id ?? Guid.CreateVersion7(),
        ProjectId = projectId,
        Name = "support-reply",
        StartTime = Start,
        Tags = ["test"],
    };

    internal static Observation NewObservation(Guid projectId, Guid traceId, Guid? id = null) => new()
    {
        Id = id ?? Guid.CreateVersion7(),
        TraceId = traceId,
        ProjectId = projectId,
        Type = ObservationType.Generation,
        StartTime = Start,
        Model = "gpt-4o-mini",
        InputTokens = 10,
        OutputTokens = 20,
        TotalTokens = 30,
        Cost = 0.0001m,
    };

    private async Task<IngestionWriteResult> WriteAsync(string connectionString, IReadOnlyList<IngestionItem> items)
    {
        await using var db = PostgresFixture.CreateContext(connectionString);
        return await new IngestionWriter(db, NullLogger<IngestionWriter>.Instance).WriteAsync(items, Ct);
    }

    private async Task<(string ConnectionString, Guid ProjectId, Guid OtherProjectId)> CreateDatabaseAsync()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using AppDbContext db = PostgresFixture.CreateContext(connectionString);
        var project = new Project { Name = "demo" };
        var other = new Project { Name = "other" };
        db.Projects.AddRange(project, other);
        await db.SaveChangesAsync(Ct);
        return (connectionString, project.Id, other.Id);
    }
}
