using System.Net;
using System.Net.Http.Json;
using System.Text;
using LlmObservability.Server.Ingestion;
using LlmObservability.Server.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace LlmObservability.Server.Tests.Ingestion;

/// <summary>HTTP tests for POST /api/v1/ingest with a real server (Postgres is only needed for the API key).</summary>
public sealed class IngestEndpointTests(PostgresFixture postgres)
{
    private static readonly Uri IngestUrl = new("/api/v1/ingest", UriKind.Relative);

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Without_api_key_returns_401()
    {
        var (connectionString, _) = await postgres.CreateDatabaseWithApiKeyAsync(Ct);
        await using var factory = new ServerFactory(connectionString);
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(IngestUrl, Json(Batch(TraceJson())), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "batch": [] }""")]
    [InlineData("""{ "batch": "nope" }""")]
    [InlineData("""[ 1, 2 ]""")]
    public async Task Malformed_request_returns_400(string body)
    {
        await using var server = await StartAsync();

        using var response = await server.PostAsync(body, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Too_many_items_returns_413()
    {
        await using var server = await StartAsync();
        var items = Enumerable.Range(0, IngestionLimits.MaxBatchItems + 1).Select(_ => TraceJson());

        using var response = await server.PostAsync(Batch([.. items]), Ct);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task Too_large_body_returns_413()
    {
        await using var server = await StartAsync();
        var huge = new string('x', (int)IngestionLimits.MaxRequestBodyBytes);
        var item = $$"""{ "type": "trace", "id": "{{Guid.CreateVersion7()}}", "startTime": "2026-12-09T09:00:00Z", "metadata": { "blob": "{{huge}}" } }""";

        using var response = await server.PostAsync(Batch(item), Ct);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task Mixed_batch_accepts_valid_items_rejects_invalid_ones_and_queues_them_for_the_key_project()
    {
        await using var server = await StartAsync();
        var traceId = Guid.CreateVersion7();
        var batch = Batch(
            TraceJson(traceId),
            """{ "type": "trace", "id": "bad-id", "startTime": "2026-12-09T09:00:00Z" }""",
            ObservationJson(traceId));

        using var response = await server.PostAsync(batch, Ct);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<IngestionResponse>(Ct);
        Assert.Equal(2, body!.Accepted);
        var rejected = Assert.Single(body.Rejected);
        Assert.Equal(1, rejected.Index);
        Assert.Equal("bad-id", rejected.Id);

        var queued = server.DrainQueue();
        Assert.Equal(2, queued.Count);
        var trace = Assert.IsType<TraceIngestionItem>(queued[0]).Trace;
        var observation = Assert.IsType<ObservationIngestionItem>(queued[1]).Observation;
        Assert.Equal(traceId, trace.Id);
        Assert.Equal(server.ProjectId, trace.ProjectId);
        Assert.Equal(server.ProjectId, observation.ProjectId);
    }

    [Fact]
    public async Task Full_queue_returns_503_with_retry_after()
    {
        await using var server = await StartAsync(queueCapacity: 1);

        using var response = await server.PostAsync(Batch(TraceJson(), TraceJson()), Ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(IngestionLimits.RetryAfterSeconds), response.Headers.RetryAfter?.Delta);
    }

    private async Task<TestServerWithKey> StartAsync(int? queueCapacity = null)
    {
        var (connectionString, apiKey) = await postgres.CreateDatabaseWithApiKeyAsync(Ct);
        var settings = queueCapacity is null
            ? null
            : new Dictionary<string, string?> { [ServerConstants.IngestionQueueCapacityKey] = queueCapacity.ToString() };
        var factory = new ServerFactory(connectionString, settings: settings, runIngestionWorker: false);
        return new TestServerWithKey(factory, apiKey.PlainKey, apiKey.ApiKey.ProjectId);
    }

    private static string TraceJson(Guid? id = null) =>
        $$"""{ "type": "trace", "id": "{{id ?? Guid.CreateVersion7()}}", "name": "support-reply", "startTime": "2026-12-09T09:00:00Z" }""";

    private static string ObservationJson(Guid traceId) =>
        $$"""
        { "type": "observation", "id": "{{Guid.CreateVersion7()}}", "traceId": "{{traceId}}",
          "observationType": "generation", "startTime": "2026-12-09T09:00:00Z", "model": "gpt-4o-mini",
          "usage": { "inputTokens": 10, "outputTokens": 20 } }
        """;

    private static string Batch(params string[] items) =>
        $$"""{ "sdk": { "name": "dotnet", "version": "0.1.0" }, "batch": [{{string.Join(",", items)}}] }""";

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    /// <summary>A running server plus a valid API key for its project.</summary>
    private sealed class TestServerWithKey(ServerFactory factory, string apiKey, Guid projectId) : IAsyncDisposable
    {
        public Guid ProjectId { get; } = projectId;

        public async Task<HttpResponseMessage> PostAsync(string body, CancellationToken ct)
        {
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add(ServerConstants.ApiKeyHeader, apiKey);
            using var content = Json(body);
            return await client.PostAsync(IngestUrl, content, ct);
        }

        /// <summary>Reads what the endpoint queued (the background worker is switched off in these tests).</summary>
        public List<IngestionItem> DrainQueue()
        {
            var reader = factory.Services.GetRequiredService<IngestionQueue>().Reader;
            var items = new List<IngestionItem>();
            while (reader.TryRead(out var item))
            {
                items.Add(item);
            }

            return items;
        }

        public ValueTask DisposeAsync() => factory.DisposeAsync();
    }
}
