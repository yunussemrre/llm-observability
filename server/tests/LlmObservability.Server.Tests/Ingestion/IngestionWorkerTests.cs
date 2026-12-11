using System.Net;
using System.Text;
using LlmObservability.Server.Data;
using LlmObservability.Server.Domain;
using LlmObservability.Server.Ingestion;
using LlmObservability.Server.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace LlmObservability.Server.Tests.Ingestion;

/// <summary>The background worker: end to end through HTTP, and the drain on shutdown.</summary>
public sealed class IngestionWorkerTests(PostgresFixture postgres)
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(15);

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Ingested_batch_reaches_the_database()
    {
        var (connectionString, apiKey) = await postgres.CreateDatabaseWithApiKeyAsync(Ct);
        await using var factory = new ServerFactory(connectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ServerConstants.ApiKeyHeader, apiKey.PlainKey);
        var traceId = Guid.CreateVersion7();
        var body = $$"""
            { "batch": [
              { "type": "observation", "id": "{{Guid.CreateVersion7()}}", "traceId": "{{traceId}}",
                "observationType": "generation", "startTime": "2026-12-09T09:00:00Z", "model": "gpt-4o-mini" },
              { "type": "trace", "id": "{{traceId}}", "name": "support-reply", "startTime": "2026-12-09T09:00:00Z" }
            ] }
            """;

        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(new Uri("/api/v1/ingest", UriKind.Relative), content, Ct);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var trace = await WaitForTraceAsync(connectionString, traceId);
        Assert.Equal("support-reply", trace.Name);
        Assert.Equal(apiKey.ApiKey.ProjectId, trace.ProjectId);
        await using var db = PostgresFixture.CreateContext(connectionString);
        Assert.Equal(1, await db.Observations.CountAsync(o => o.TraceId == traceId, Ct));
    }

    [Fact]
    public async Task Items_still_queued_at_shutdown_are_written()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddDbContext<AppDbContext>(options => options.UseAppDatabase(connectionString))
            .AddScoped<IngestionWriter>()
            .BuildServiceProvider();
        var projectId = await AddProjectAsync(connectionString);
        var queue = new IngestionQueue(100);
        var traces = Enumerable.Range(0, 3).Select(_ => IngestionWriterTests.NewTrace(projectId)).ToList();
        Assert.True(queue.TryEnqueue([.. traces.Select(t => new TraceIngestionItem(t))]));
        var worker = new IngestionWorker(
            queue, services.GetRequiredService<IServiceScopeFactory>(), NullLogger<IngestionWorker>.Instance);

        // What ExecuteAsync runs after the stopping token fires.
        await worker.DrainAsync();

        await using var db = PostgresFixture.CreateContext(connectionString);
        Assert.Equal(3, await db.Traces.CountAsync(Ct));
    }

    private async Task<Trace> WaitForTraceAsync(string connectionString, Guid traceId)
    {
        var deadline = DateTime.UtcNow + WaitLimit;
        while (true)
        {
            await using var db = PostgresFixture.CreateContext(connectionString);
            var trace = await db.Traces.AsNoTracking().SingleOrDefaultAsync(t => t.Id == traceId && t.Name != null, Ct);
            if (trace is not null)
            {
                return trace;
            }

            Assert.True(DateTime.UtcNow < deadline, "The worker did not write the batch in time.");
            await Task.Delay(TimeSpan.FromMilliseconds(100), Ct);
        }
    }

    private async Task<Guid> AddProjectAsync(string connectionString)
    {
        await using var db = PostgresFixture.CreateContext(connectionString);
        var project = new Project { Name = "demo" };
        db.Projects.Add(project);
        await db.SaveChangesAsync(Ct);
        return project.Id;
    }
}
