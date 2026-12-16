using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace LlmObservability.Sdk.Export;

/// <summary>
/// Sends one batch to <c>POST /api/v1/ingest</c>. Never throws. Temporary failures (network error, timeout, 5xx,
/// 408, 429) are retried with exponential backoff; when the retries run out, or the failure is permanent
/// (400, 401, 403, other 4xx), the batch is dropped and logged (throttled).
/// </summary>
internal sealed class TelemetrySender
{
    /// <summary>The SDK version sent to the server (package version, without the "+commit" suffix).</summary>
    public static readonly string SdkVersion = ReadSdkVersion();

    /// <summary>Retries after the first attempt, so a batch is tried at most 4 times.</summary>
    internal const int MaxRetries = 3;

    internal static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(1);

    /// <summary>Upper limit for one wait, also for a server's <c>Retry-After</c>: the queue is blocked meanwhile.</summary>
    internal static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    /// <summary>Random extra wait (0 to 20 %) so many apps do not retry at the same moment.</summary>
    internal const double MaxJitter = 0.2;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<TelemetrySender> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly LogThrottle _failureWarning;
    private readonly LogThrottle _rejectedWarning;
    private long _droppedItems;

    public TelemetrySender(IHttpClientFactory httpClientFactory, ILogger<TelemetrySender> logger, TimeProvider timeProvider)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _timeProvider = timeProvider;
        _failureWarning = new LogThrottle(timeProvider, LogThrottle.DefaultInterval);
        _rejectedWarning = new LogThrottle(timeProvider, LogThrottle.DefaultInterval);
    }

    /// <summary>Items that could not be delivered (sending failed or the server rejected them).</summary>
    public long DroppedItems => Interlocked.Read(ref _droppedItems);

    /// <summary>Applies the endpoint, API key and User-Agent to the SDK's named client.</summary>
    public static void ConfigureHttpClient(HttpClient client, LlmObservabilityOptions options)
    {
        // A trailing slash keeps a base path (e.g. https://host/observability/) when the ingest path is appended.
        var endpoint = options.Endpoint!.AbsoluteUri;
        client.BaseAddress = new Uri(endpoint.EndsWith('/') ? endpoint : endpoint + "/");
        client.Timeout = TimeSpan.FromSeconds(30);

        // Remove first: if AddLlmObservability is called twice, this runs twice for the same client.
        client.DefaultRequestHeaders.Remove(LlmObservabilityConstants.ApiKeyHeader);
        client.DefaultRequestHeaders.Add(LlmObservabilityConstants.ApiKeyHeader, options.ApiKey);
        client.DefaultRequestHeaders.UserAgent.Clear();
        client.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue(LlmObservabilityConstants.UserAgentProduct, SdkVersion));
    }

    /// <param name="batch">The items to send.</param>
    /// <param name="cancellationToken">Cancels everything, including a request in flight.</param>
    /// <param name="stopRetrying">Cancels only the waits between retries; a request in flight still finishes.</param>
    public async Task SendAsync(
        IReadOnlyList<TelemetryItem> batch, CancellationToken cancellationToken, CancellationToken stopRetrying = default)
    {
        if (batch.Count == 0)
        {
            return;
        }

        try
        {
            await SendOrSplitAsync(batch, cancellationToken, stopRetrying).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested || stopRetrying.IsCancellationRequested)
        {
            ReportFailure(batch.Count, "the app is shutting down and the send did not finish in time");
        }
        catch (OperationCanceledException ex)
        {
            ReportFailure(batch.Count, "the request timed out", ex);
        }
        catch (HttpRequestException ex)
        {
            ReportFailure(batch.Count, $"the server could not be reached ({ex.Message})", ex);
        }
#pragma warning disable CA1031 // Catch-all on purpose: sending telemetry must never break the app.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            ReportFailure(batch.Count, "an unexpected error occurred", ex);
        }
    }

    private async Task SendOrSplitAsync(
        IReadOnlyList<TelemetryItem> batch, CancellationToken cancellationToken, CancellationToken stopRetrying)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(
            new IngestionRequest(new SdkInfo(LlmObservabilityConstants.SdkName, SdkVersion), batch),
            TelemetryContract.JsonOptions);

        for (var attempt = 1; ; attempt++)
        {
            string reason;
            Exception? exception = null;
            TimeSpan? serverDelay = null;

            try
            {
                using var content = new ByteArrayContent(body); // sets Content-Length, so an oversized body fails fast
                content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

                var client = _httpClientFactory.CreateClient(LlmObservabilityConstants.HttpClientName);
                using var response = await client
                    .PostAsync(new Uri(TelemetryContract.IngestPath, UriKind.Relative), content, cancellationToken)
                    .ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                {
                    await LogRejectedItemsAsync(response, cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (response.StatusCode == HttpStatusCode.RequestEntityTooLarge)
                {
                    if (batch.Count == 1)
                    {
                        // Usually a huge prompt or response. Set CaptureContent = false if this happens often.
                        ReportFailure(1, $"one item is larger than the server's request limit ({body.Length} bytes)");
                        return;
                    }

                    // Too big together: send the halves separately (each half follows the same retry rules).
                    var half = batch.Count / 2;
                    await SendOrSplitAsync([.. batch.Take(half)], cancellationToken, stopRetrying).ConfigureAwait(false);
                    await SendOrSplitAsync([.. batch.Skip(half)], cancellationToken, stopRetrying).ConfigureAwait(false);
                    return;
                }

                if (!IsRetryable(response.StatusCode))
                {
                    ReportFailure(batch.Count, response.StatusCode == HttpStatusCode.Unauthorized
                        ? $"the server rejected the API key (HTTP 401); check {LlmObservabilityConstants.ConfigurationSection}:ApiKey"
                        : $"the server answered HTTP {(int)response.StatusCode}");
                    return;
                }

                reason = $"the server answered HTTP {(int)response.StatusCode}";
                serverDelay = ReadRetryAfter(response);
            }
            catch (HttpRequestException ex)
            {
                reason = $"the server could not be reached ({ex.Message})";
                exception = ex;
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                reason = "the request timed out";
                exception = ex;
            }

            if (attempt > MaxRetries)
            {
                ReportFailure(batch.Count, $"{reason}, gave up after {attempt} attempts", exception);
                return;
            }

            await WaitAsync(GetDelay(attempt, serverDelay), cancellationToken, stopRetrying).ConfigureAwait(false);
        }
    }

    /// <summary>Temporary failures only: a 4xx other than 408/429 will not get better by sending it again.</summary>
    private static bool IsRetryable(HttpStatusCode status) =>
        status is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int)status >= 500;

    private TimeSpan? ReadRetryAfter(HttpResponseMessage response)
    {
        var retryAfter = response.Headers.RetryAfter;
        var delay = retryAfter?.Delta ?? (retryAfter?.Date - _timeProvider.GetUtcNow());
        return delay is { } d ? (d < TimeSpan.Zero ? TimeSpan.Zero : d > MaxDelay ? MaxDelay : d) : null;
    }

    /// <summary>The server's <c>Retry-After</c> wins; otherwise 1 s, 2 s, 4 s (capped) plus jitter.</summary>
    private static TimeSpan GetDelay(int attempt, TimeSpan? serverDelay)
    {
        if (serverDelay is { } fromServer)
        {
            return fromServer;
        }

        var backoff = TimeSpan.FromTicks(Math.Min(InitialDelay.Ticks << (attempt - 1), MaxDelay.Ticks));
#pragma warning disable CA5394 // Not security related: the randomness only spreads retries over time.
        var jitter = Random.Shared.NextDouble() * MaxJitter;
#pragma warning restore CA5394
        return backoff + (backoff * jitter);
    }

    /// <summary>Waits between two attempts; cancelled by either token (shutdown).</summary>
    private async Task WaitAsync(TimeSpan delay, CancellationToken cancellationToken, CancellationToken stopRetrying)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, stopRetrying);
        await Task.Delay(delay, _timeProvider, linked.Token).ConfigureAwait(false);
    }

    private async Task LogRejectedItemsAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        IngestionResponse? result;
        try
        {
            result = await response.Content
                .ReadFromJsonAsync<IngestionResponse>(TelemetryContract.JsonOptions, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (JsonException)
        {
            return; // accepted; the details are only used for logging
        }

        if (result?.Rejected is not { Count: > 0 } rejected)
        {
            return;
        }

        Interlocked.Add(ref _droppedItems, rejected.Count);
        if (_rejectedWarning.ShouldLog())
        {
            // Only the reason: item content may be sensitive.
            _logger.LogWarning(
                "The LLM observability server rejected {Rejected} item(s) of a batch. First reason: {Reason}",
                rejected.Count,
                rejected[0].Reason);
        }
    }

    private void ReportFailure(int itemCount, string reason, Exception? exception = null)
    {
        var dropped = Interlocked.Add(ref _droppedItems, itemCount);
        if (_failureWarning.ShouldLog())
        {
            _logger.LogWarning(
                exception,
                "Could not send {Count} item(s) to the LLM observability server: {Reason}. Dropped so far: {Dropped}.",
                itemCount,
                reason,
                dropped);
        }
    }

    private static string ReadSdkVersion()
    {
        var version = typeof(TelemetrySender).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var plus = version.IndexOf('+', StringComparison.Ordinal);
        return plus < 0 ? version : version[..plus];
    }
}
