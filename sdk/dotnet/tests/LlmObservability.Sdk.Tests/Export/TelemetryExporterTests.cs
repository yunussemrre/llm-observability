using System.Net;
using System.Text.Json;
using LlmObservability.Sdk.Export;
using LlmObservability.Sdk.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace LlmObservability.Sdk.Tests.Export;

/// <summary>Batching, sending and shutdown flush, against a fake server (<see cref="FakeHttpHandler"/>).</summary>
public sealed class TelemetryExporterTests : IDisposable
{
    private const string ApiKey = "llmobs_test-key-not-a-real-secret-0123456789abcd";
    private static readonly DateTimeOffset T0 = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    private readonly FakeTimeProvider _time = new(T0);
    private readonly CapturingLoggerProvider _logs = new();
    private readonly List<ServiceProvider> _providers = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Full_batches_are_read_without_waiting_and_the_rest_after_the_flush_interval()
    {
        var setup = Create();
        Enqueue(setup.Queue, 250);

        Assert.Equal(100, (await setup.Exporter.ReadBatchAsync(Ct)).Count);
        Assert.Equal(100, (await setup.Exporter.ReadBatchAsync(Ct)).Count);

        var last = setup.Exporter.ReadBatchAsync(Ct);
        Assert.False(last.IsCompleted); // 50 items: waits for more or for the flush interval
        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(50, (await last.WaitAsync(WaitLimit, Ct)).Count);
    }

    [Fact]
    public async Task Partial_batch_is_not_sent_before_the_flush_interval()
    {
        var setup = Create();
        Enqueue(setup.Queue, 30);

        var batch = setup.Exporter.ReadBatchAsync(Ct);
        _time.Advance(TimeSpan.FromMilliseconds(1900));
        Assert.False(batch.IsCompleted);

        Enqueue(setup.Queue, 5); // arrives in time: joins the same batch
        _time.Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal(35, (await batch.WaitAsync(WaitLimit, Ct)).Count);
    }

    [Fact]
    public async Task Request_matches_the_ingestion_contract()
    {
        var setup = Create();

        await setup.Sender.SendAsync([NewTrace(), NewObservation()], Ct);

        var request = Assert.Single(setup.Http.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("http://localhost:5080/api/v1/ingest"), request.Uri);
        Assert.Equal(ApiKey, request.Headers["x-api-key"]);
        Assert.StartsWith("llm-observability-dotnet/", request.Headers["User-Agent"], StringComparison.Ordinal);

        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal("dotnet", body.RootElement.GetProperty("sdk").GetProperty("name").GetString());
        Assert.False(string.IsNullOrEmpty(body.RootElement.GetProperty("sdk").GetProperty("version").GetString()));
        var batch = body.RootElement.GetProperty("batch");
        Assert.Equal("trace", batch[0].GetProperty("type").GetString());
        Assert.Equal("observation", batch[1].GetProperty("type").GetString());
    }

    [Fact]
    public async Task Endpoint_with_a_base_path_keeps_it()
    {
        var setup = Create(endpoint: "http://example.test/observability");

        await setup.Sender.SendAsync([NewTrace()], Ct);

        Assert.Equal(new Uri("http://example.test/observability/api/v1/ingest"), Assert.Single(setup.Http.Requests).Uri);
    }

    [Fact]
    public async Task Items_still_queued_at_shutdown_are_sent()
    {
        var setup = Create();
        Enqueue(setup.Queue, 250);

        await setup.Exporter.StartAsync(Ct);
        await setup.Exporter.StopAsync(Ct);

        Assert.Equal(250, setup.Http.Requests.Sum(r => r.BatchCount));
        Assert.All(setup.Http.Requests, r => Assert.InRange(r.BatchCount, 1, 100));
    }

    [Fact]
    public async Task Items_are_flushed_even_if_the_send_loop_never_ran()
    {
        // What happens when the host stops before BackgroundService's Task.Run starts ExecuteAsync.
        var setup = Create();
        Enqueue(setup.Queue, 120);

        await setup.Exporter.StopAsync(Ct);

        Assert.Equal(120, setup.Http.Requests.Sum(r => r.BatchCount));
    }

    [Fact]
    public async Task Exporter_sends_a_partial_batch_when_the_flush_interval_passes()
    {
        var setup = Create();
        await setup.Exporter.StartAsync(Ct);

        Enqueue(setup.Queue, 3);
        await WaitUntilAsync(() => !setup.Exporter.ExecuteTask!.IsCompleted && setup.Queue.Reader.Count == 0);
        _time.Advance(TimeSpan.FromSeconds(2));
        await WaitUntilAsync(() => setup.Http.Requests.Count == 1);

        Assert.Equal(3, setup.Http.Requests[0].BatchCount);
        await setup.Exporter.StopAsync(Ct);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "HTTP 400")]
    [InlineData(HttpStatusCode.Unauthorized, "LlmObservability:ApiKey")]
    [InlineData(HttpStatusCode.Forbidden, "HTTP 403")]
    [InlineData(HttpStatusCode.NotFound, "HTTP 404")]
    public async Task Permanent_failure_is_not_retried_and_the_batch_is_dropped_and_logged(HttpStatusCode status, string expectedInLog)
    {
        var calls = 0;
        var setup = Create(_ => Interlocked.Increment(ref calls) == 1 ? new HttpResponseMessage(status) : FakeHttpHandler.Accepted());

        await setup.Sender.SendAsync([NewTrace(), NewTrace()], Ct); // fails, no waiting
        await setup.Sender.SendAsync([NewTrace()], Ct);             // the next batch still goes out

        Assert.Equal(2, setup.Http.Requests.Count);
        Assert.Equal(2, setup.Sender.DroppedItems);
        var warning = Assert.Single(Warnings());
        Assert.Contains(expectedInLog, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ApiKey, warning.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task Temporary_failures_are_retried_until_the_batch_is_delivered(HttpStatusCode status)
    {
        var calls = 0;
        var setup = Create(_ => Interlocked.Increment(ref calls) <= 2 ? new HttpResponseMessage(status) : FakeHttpHandler.Accepted());

        await CompleteAsync(setup.Sender.SendAsync([NewTrace(), NewTrace()], Ct));

        Assert.Equal(3, setup.Http.Requests.Count);
        Assert.All(setup.Http.Requests, r => Assert.Equal(2, r.BatchCount));
        Assert.Equal(0, setup.Sender.DroppedItems);
        Assert.Empty(Warnings());
    }

    [Fact]
    public async Task Network_error_is_retried()
    {
        var calls = 0;
        var setup = Create(_ => Interlocked.Increment(ref calls) == 1
            ? throw new HttpRequestException("Connection refused")
            : FakeHttpHandler.Accepted());

        await CompleteAsync(setup.Sender.SendAsync([NewTrace()], Ct));

        Assert.Equal(2, setup.Http.Requests.Count);
        Assert.Equal(0, setup.Sender.DroppedItems);
    }

    [Fact]
    public async Task Request_timeout_is_retried()
    {
        var calls = 0;
        var setup = Create(_ => Interlocked.Increment(ref calls) == 1
            ? throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout")
            : FakeHttpHandler.Accepted());

        await CompleteAsync(setup.Sender.SendAsync([NewTrace()], Ct));

        Assert.Equal(2, setup.Http.Requests.Count);
        Assert.Equal(0, setup.Sender.DroppedItems);
    }

    [Fact]
    public async Task Waits_grow_exponentially_with_a_little_jitter()
    {
        var times = new List<DateTimeOffset>();
        var setup = Create(_ =>
        {
            times.Add(_time.GetUtcNow());
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });

        await CompleteAsync(setup.Sender.SendAsync([NewTrace()], Ct), step: TimeSpan.FromMilliseconds(50));

        Assert.Equal(4, times.Count);
        var step = TimeSpan.FromMilliseconds(50);
        for (var i = 0; i < 3; i++)
        {
            var baseDelay = TimeSpan.FromSeconds(1 << i); // 1 s, 2 s, 4 s
            var gap = times[i + 1] - times[i];
            Assert.InRange(gap, baseDelay, (baseDelay * (1 + TelemetrySender.MaxJitter)) + step);
        }
    }

    [Fact]
    public async Task Gives_up_after_all_attempts_and_logs_one_warning()
    {
        var setup = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        await CompleteAsync(setup.Sender.SendAsync([NewTrace(), NewTrace()], Ct));

        Assert.Equal(4, setup.Http.Requests.Count); // 1 attempt + 3 retries
        Assert.Equal(2, setup.Sender.DroppedItems);
        var warning = Assert.Single(Warnings());
        Assert.Contains("HTTP 500", warning.Message, StringComparison.Ordinal);
        Assert.Contains("4 attempts", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Retry_after_from_the_server_decides_the_wait()
    {
        var calls = 0;
        var setup = Create(_ =>
        {
            if (Interlocked.Increment(ref calls) > 1)
            {
                return FakeHttpHandler.Accepted();
            }

            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(10));
            return response;
        });

        var send = setup.Sender.SendAsync([NewTrace()], Ct);
        await WaitUntilAsync(() => setup.Http.Requests.Count == 1);
        await Task.Delay(50, Ct); // let the sender reach its wait

        _time.Advance(TimeSpan.FromMilliseconds(9900));
        await Task.Delay(50, Ct);
        Assert.Single(setup.Http.Requests);

        _time.Advance(TimeSpan.FromMilliseconds(100));
        await send.WaitAsync(WaitLimit, Ct);
        Assert.Equal(2, setup.Http.Requests.Count);
    }

    [Fact]
    public async Task Stopping_during_a_retry_wait_returns_promptly_and_drops_the_batch()
    {
        var setup = Create(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using var stop = new CancellationTokenSource();

        var send = setup.Sender.SendAsync([NewTrace()], CancellationToken.None, stop.Token);
        await WaitUntilAsync(() => setup.Http.Requests.Count == 1);
        await Task.Delay(50, Ct); // let the sender reach its wait
        await stop.CancelAsync();

        await send.WaitAsync(WaitLimit, Ct); // no time advanced: only the cancellation can end the wait
        Assert.Single(setup.Http.Requests);
        Assert.Equal(1, setup.Sender.DroppedItems);
        Assert.Contains("shutting down", Assert.Single(Warnings()).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Too_large_halves_follow_the_retry_rules()
    {
        // The first request is too big; then the first half fails once with 503 before it succeeds.
        var halfFailed = false;
        var setup = Create(r =>
        {
            if (r.BatchCount > 2)
            {
                return new HttpResponseMessage(HttpStatusCode.RequestEntityTooLarge);
            }

            if (!halfFailed)
            {
                halfFailed = true;
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            }

            return FakeHttpHandler.Accepted();
        });

        await CompleteAsync(setup.Sender.SendAsync([.. Enumerable.Range(0, 4).Select(_ => NewTrace())], Ct));

        Assert.Equal(4, setup.Http.Requests.Where(r => r.BatchCount <= 2).Sum(r => r.BatchCount) - 2); // 2 + 2 delivered, 2 sent twice
        Assert.Equal(0, setup.Sender.DroppedItems);
    }

    [Fact]
    public async Task Server_that_is_down_never_breaks_the_app_and_the_host_stops_in_time()
    {
        var setup = Create(_ => throw new HttpRequestException("Connection refused"));
        await setup.Exporter.StartAsync(Ct);

        // 12,000 recorded calls against a queue of 10,000: nothing throws, the oldest items are dropped.
        var enqueue = Record.Exception(() => Enqueue(setup.Queue, 12_000));

        Assert.Null(enqueue);
        Assert.True(setup.Queue.Reader.Count <= 10_000);
        Assert.True(setup.Queue.DroppedCount > 0);

        // Stopping cancels the retry wait; the final flush is bounded by its own 5 s limit.
        await CompleteAsync(setup.Exporter.StopAsync(Ct));
    }

    [Fact]
    public async Task Too_large_batch_is_split_until_it_fits()
    {
        // The fake server takes at most 2 items per request.
        var setup = Create(r => r.BatchCount > 2 ? new HttpResponseMessage(HttpStatusCode.RequestEntityTooLarge) : FakeHttpHandler.Accepted());

        await setup.Sender.SendAsync([.. Enumerable.Range(0, 5).Select(_ => NewTrace())], Ct);

        var delivered = setup.Http.Requests.Where(r => r.BatchCount <= 2).Sum(r => r.BatchCount);
        Assert.Equal(5, delivered);
        Assert.Equal(0, setup.Sender.DroppedItems);
    }

    [Fact]
    public async Task Single_item_over_the_size_limit_is_dropped()
    {
        var setup = Create(_ => new HttpResponseMessage(HttpStatusCode.RequestEntityTooLarge));

        await setup.Sender.SendAsync([NewTrace()], Ct);

        Assert.Single(setup.Http.Requests);
        Assert.Equal(1, setup.Sender.DroppedItems);
        Assert.Contains("larger than the server's request limit", Assert.Single(Warnings()).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Items_rejected_by_the_server_are_logged_with_the_reason()
    {
        var setup = Create(_ => FakeHttpHandler.Accepted(
            """{"accepted":1,"rejected":[{"index":1,"id":"abc","reason":"'model' must be at most 200 characters."}]}"""));

        await setup.Sender.SendAsync([NewTrace(), NewObservation()], Ct);

        Assert.Equal(1, setup.Sender.DroppedItems);
        var warning = Assert.Single(Warnings());
        Assert.Contains("rejected 1 item(s)", warning.Message, StringComparison.Ordinal);
        Assert.Contains("'model' must be at most 200 characters.", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddLlmObservability_registers_the_exporter_once()
    {
        var services = new ServiceCollection();
        services.AddLlmObservability(Configure());
        services.AddLlmObservability(Configure());
        using var provider = services.BuildServiceProvider();

        Assert.Single(provider.GetServices<IHostedService>().OfType<TelemetryExporter>());
    }

    public void Dispose()
    {
        foreach (var provider in _providers)
        {
            provider.Dispose();
        }
    }

    private Setup Create(Func<RecordedRequest, HttpResponseMessage>? respond = null, string endpoint = "http://localhost:5080")
    {
        var http = new FakeHttpHandler(respond);
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(_logs));
        services.AddLlmObservability(Configure(endpoint));
        services.AddSingleton<TimeProvider>(_time);
        services.AddHttpClient(LlmObservabilityConstants.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => http);
        var provider = services.BuildServiceProvider();
        _providers.Add(provider);

        return new Setup(
            provider.GetRequiredService<TelemetryQueue>(),
            provider.GetRequiredService<TelemetrySender>(),
            provider.GetServices<IHostedService>().OfType<TelemetryExporter>().Single(),
            http);
    }

    private static Action<LlmObservabilityOptions> Configure(string endpoint = "http://localhost:5080") => o =>
    {
        o.Endpoint = new Uri(endpoint);
        o.ApiKey = ApiKey;
    };

    private List<LogEntry> Warnings() => [.. _logs.Entries.Where(e => e.Level >= LogLevel.Warning)];

    private static void Enqueue(TelemetryQueue queue, int count)
    {
        for (var i = 0; i < count; i++)
        {
            queue.Enqueue(NewTrace());
        }
    }

    private static TraceItem NewTrace() => new() { Id = Guid.CreateVersion7(), Name = "t", StartTime = T0 };

    private static ObservationItem NewObservation() => new()
    {
        Id = Guid.CreateVersion7(),
        TraceId = Guid.CreateVersion7(),
        ObservationType = TelemetryContract.Generation,
        StartTime = T0,
        Status = TelemetryContract.Success,
    };

    /// <summary>Moves the fake clock forward until the task is done, so retry waits pass without real delays.</summary>
    private async Task CompleteAsync(Task task, TimeSpan? step = null)
    {
        var deadline = DateTime.UtcNow + WaitLimit;
        while (!task.IsCompleted)
        {
            Assert.True(DateTime.UtcNow < deadline, "Task did not complete in time.");
            _time.Advance(step ?? TimeSpan.FromSeconds(1));
            await Task.Delay(2, Ct);
        }

        await task;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + WaitLimit;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Condition not met in time.");
            await Task.Delay(10, Ct);
        }
    }

    private sealed record Setup(TelemetryQueue Queue, TelemetrySender Sender, TelemetryExporter Exporter, FakeHttpHandler Http);
}
