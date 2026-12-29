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

    [Fact]
    public async Task Trace_totals_sum_all_observations_whatever_the_arrival_order()
    {
        var (connectionString, projectId, _) = await CreateDatabaseAsync();
        var trace = NewTrace(projectId);

        // Observation first (stub trace), then the trace, then a second observation in a later group.
        await WriteAsync(connectionString, [new ObservationIngestionItem(NewObservation(projectId, trace.Id))]);
        await WriteAsync(connectionString, [new TraceIngestionItem(trace)]);
        await WriteAsync(connectionString, [new ObservationIngestionItem(NewObservation(projectId, trace.Id))]);

        var stored = await ReadTraceAsync(connectionString);
        Assert.Equal(20, stored.TotalInputTokens);
        Assert.Equal(40, stored.TotalOutputTokens);
        Assert.Equal(0.0002m, stored.TotalCost);
        Assert.False(stored.HasError);
    }

    [Fact]
    public async Task Resending_an_observation_does_not_double_the_totals()
    {
        var (connectionString, projectId, _) = await CreateDatabaseAsync();
        var trace = NewTrace(projectId);
        IngestionItem[] items = [new TraceIngestionItem(trace), new ObservationIngestionItem(NewObservation(projectId, trace.Id))];

        await WriteAsync(connectionString, items);
        await WriteAsync(connectionString, items);

        var stored = await ReadTraceAsync(connectionString);
        Assert.Equal(10, stored.TotalInputTokens);
        Assert.Equal(20, stored.TotalOutputTokens);
        Assert.Equal(0.0001m, stored.TotalCost);
    }

    [Fact]
    public async Task One_failed_observation_marks_the_trace_as_failed_and_a_fix_clears_it()
    {
        var (connectionString, projectId, _) = await CreateDatabaseAsync();
        var trace = NewTrace(projectId);
        var failed = NewObservation(projectId, trace.Id);
        failed.Status = ObservationStatus.Error;
        failed.InputTokens = null;
        failed.Cost = null;
        failed.Model = "llama3.2"; // no price for it, so its cost stays null (counts as 0 in the total)

        await WriteAsync(connectionString, [
            new TraceIngestionItem(trace),
            new ObservationIngestionItem(NewObservation(projectId, trace.Id)),
            new ObservationIngestionItem(failed),
        ]);
        var afterError = await ReadTraceAsync(connectionString);

        failed.Status = ObservationStatus.Success; // the SDK re-sends the same id with a new status
        await WriteAsync(connectionString, [new ObservationIngestionItem(failed)]);
        var afterFix = await ReadTraceAsync(connectionString);

        Assert.True(afterError.HasError);
        Assert.Equal(10, afterError.TotalInputTokens); // null tokens/cost count as 0
        Assert.Equal(0.0001m, afterError.TotalCost);
        Assert.False(afterFix.HasError);
    }

    [Fact]
    public async Task Observation_without_cost_gets_it_from_the_seeded_price_table_and_the_trace_total_follows()
    {
        var (connectionString, projectId, _) = await CreateDatabaseAsync();
        var trace = NewTrace(projectId);
        var observation = NewObservation(projectId, trace.Id);
        observation.Cost = null;
        observation.Model = "gpt-4o-mini-2024-07-18";
        observation.InputTokens = 1000;
        observation.OutputTokens = 500;

        await WriteAsync(connectionString, [new TraceIngestionItem(trace), new ObservationIngestionItem(observation)]);

        await using var db = PostgresFixture.CreateContext(connectionString);
        Assert.Equal(0.00045m, (await db.Observations.SingleAsync(Ct)).Cost);
        Assert.Equal(0.00045m, (await db.Traces.SingleAsync(Ct)).TotalCost);
    }

    [Fact]
    public async Task Observation_with_a_client_sent_cost_keeps_it()
    {
        var (connectionString, projectId, _) = await CreateDatabaseAsync();
        var trace = NewTrace(projectId);
        var observation = NewObservation(projectId, trace.Id);
        observation.Model = "gpt-4o-mini";
        observation.Cost = 0.5m;

        await WriteAsync(connectionString, [new TraceIngestionItem(trace), new ObservationIngestionItem(observation)]);

        await using var db = PostgresFixture.CreateContext(connectionString);
        Assert.Equal(0.5m, (await db.Observations.SingleAsync(Ct)).Cost);
    }

    [Fact]
    public async Task Observation_of_an_unpriced_model_stays_without_cost()
    {
        var (connectionString, projectId, _) = await CreateDatabaseAsync();
        var trace = NewTrace(projectId);
        var observation = NewObservation(projectId, trace.Id);
        observation.Model = "llama3.2";
        observation.Cost = null;

        await WriteAsync(connectionString, [new TraceIngestionItem(trace), new ObservationIngestionItem(observation)]);

        await using var db = PostgresFixture.CreateContext(connectionString);
        Assert.Null((await db.Observations.SingleAsync(Ct)).Cost);
        Assert.Equal(0m, (await db.Traces.SingleAsync(Ct)).TotalCost);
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

    private async Task<Trace> ReadTraceAsync(string connectionString)
    {
        await using var db = PostgresFixture.CreateContext(connectionString);
        return await db.Traces.AsNoTracking().SingleAsync(Ct);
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
