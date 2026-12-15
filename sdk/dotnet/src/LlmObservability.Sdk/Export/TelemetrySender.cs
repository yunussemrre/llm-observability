using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace LlmObservability.Sdk.Export;

/// <summary>
/// Sends one batch to <c>POST /api/v1/ingest</c>. Never throws: every failure is logged (throttled) and the batch
/// is dropped. Retrying failed batches comes with roadmap #15.
/// </summary>
internal sealed class TelemetrySender
{
    /// <summary>The SDK version sent to the server (package version, without the "+commit" suffix).</summary>
    public static readonly string SdkVersion = ReadSdkVersion();

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<TelemetrySender> _logger;
    private readonly LogThrottle _failureWarning;
    private readonly LogThrottle _rejectedWarning;
    private long _droppedItems;

    public TelemetrySender(IHttpClientFactory httpClientFactory, ILogger<TelemetrySender> logger, TimeProvider timeProvider)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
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

    public async Task SendAsync(IReadOnlyList<TelemetryItem> batch, CancellationToken cancellationToken)
    {
        if (batch.Count == 0)
        {
            return;
        }

        try
        {
            await SendOrSplitAsync(batch, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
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

    private async Task SendOrSplitAsync(IReadOnlyList<TelemetryItem> batch, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(
            new IngestionRequest(new SdkInfo(LlmObservabilityConstants.SdkName, SdkVersion), batch),
            TelemetryContract.JsonOptions);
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

            // Too big together: send the halves separately.
            var half = batch.Count / 2;
            await SendOrSplitAsync([.. batch.Take(half)], cancellationToken).ConfigureAwait(false);
            await SendOrSplitAsync([.. batch.Skip(half)], cancellationToken).ConfigureAwait(false);
            return;
        }

        ReportFailure(batch.Count, response.StatusCode switch
        {
            HttpStatusCode.Unauthorized =>
                $"the server rejected the API key (HTTP 401); check {LlmObservabilityConstants.ConfigurationSection}:ApiKey",
            _ => $"the server answered HTTP {(int)response.StatusCode}",
        });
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
