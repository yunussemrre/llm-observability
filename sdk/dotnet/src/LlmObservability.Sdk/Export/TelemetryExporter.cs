using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LlmObservability.Sdk.Export;

/// <summary>
/// Background service that drains <see cref="TelemetryQueue"/>: a batch is sent when it reaches
/// <see cref="LlmObservabilityOptions.MaxBatchSize"/> items or <see cref="LlmObservabilityOptions.FlushInterval"/>
/// after its first item, whichever comes first. On shutdown the remaining items are sent (within a time limit).
/// </summary>
internal sealed class TelemetryExporter(
    TelemetryQueue queue,
    TelemetrySender sender,
    LlmObservabilityOptions options,
    TimeProvider timeProvider,
    ILogger<TelemetryExporter> logger) : BackgroundService
{
    /// <summary>How long shutdown may spend sending what is left, so the app is not held up.</summary>
    internal static readonly TimeSpan ShutdownFlushTimeout = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (true)
            {
                var batch = await ReadBatchAsync(stoppingToken).ConfigureAwait(false);

                // Shutdown only cancels the waits between retries (that batch is dropped): a request already in
                // flight still finishes, bounded by the HttpClient timeout. Items left in the queue are flushed
                // by StopAsync.
                await sender.SendAsync(batch, CancellationToken.None, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
#pragma warning disable CA1031 // Catch-all on purpose: since .NET 8 an exception here would stop the whole app.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            logger.LogError(ex, "The LLM observability exporter stopped unexpectedly; recorded calls are no longer sent.");
        }
    }

    /// <summary>
    /// Stops the loop, then sends what is still queued. The flush lives here, not at the end of
    /// <see cref="ExecuteAsync"/>: if the host stops right after starting, <see cref="ExecuteAsync"/> may never run
    /// (BackgroundService starts it with Task.Run, which skips work whose token is already cancelled).
    /// </summary>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken).ConfigureAwait(false);
        await FlushAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Waits for the first item, then collects until the batch is full or the flush interval has passed.
    /// Throws <see cref="OperationCanceledException"/> only while waiting for the first item; a partial batch
    /// collected when shutdown starts is returned so it can still be sent.
    /// </summary>
    internal async Task<IReadOnlyList<TelemetryItem>> ReadBatchAsync(CancellationToken stoppingToken)
    {
        var reader = queue.Reader;
        await reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false);

        var batch = new List<TelemetryItem>(options.MaxBatchSize);
        using var flushTimer = new CancellationTokenSource(options.FlushInterval, timeProvider);
        using var stopOrFlush = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, flushTimer.Token);

        while (true)
        {
            while (batch.Count < options.MaxBatchSize && reader.TryRead(out var item))
            {
                batch.Add(item);
            }

            if (batch.Count >= options.MaxBatchSize)
            {
                return batch;
            }

            try
            {
                await reader.WaitToReadAsync(stopOrFlush.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stopOrFlush.IsCancellationRequested)
            {
                return batch; // flush interval reached (or shutdown): send what we have
            }
        }
    }

    /// <summary>Sends everything still queued, in batches, until the queue is empty or the time limit is reached.</summary>
    internal async Task FlushAsync()
    {
        using var timeout = new CancellationTokenSource(ShutdownFlushTimeout, timeProvider);
        var batch = new List<TelemetryItem>(options.MaxBatchSize);

        while (!timeout.IsCancellationRequested)
        {
            batch.Clear();
            while (batch.Count < options.MaxBatchSize && queue.Reader.TryRead(out var item))
            {
                batch.Add(item);
            }

            if (batch.Count == 0)
            {
                return;
            }

            await sender.SendAsync([.. batch], timeout.Token).ConfigureAwait(false);
        }
    }
}
