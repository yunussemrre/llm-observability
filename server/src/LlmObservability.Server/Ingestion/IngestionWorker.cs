using System.Data.Common;
using System.Threading.Channels;
using Npgsql;

namespace LlmObservability.Server.Ingestion;

/// <summary>
/// Background consumer of <see cref="IngestionQueue"/> (ADR 0003). Takes whatever is queued (up to
/// <see cref="MaxGroupSize"/> items) and writes it with <see cref="IngestionWriter"/>. No timer: under load the
/// groups simply get bigger.
/// </summary>
internal sealed class IngestionWorker(
    IngestionQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<IngestionWorker> logger) : BackgroundService
{
    public const int MaxGroupSize = 500;

    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (await queue.Reader.WaitToReadAsync(stoppingToken))
            {
                await WriteWithRetryAsync(ReadGroup(queue.Reader), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }

        await DrainAsync();
    }

    /// <summary>
    /// Transient DB errors (DB down, network) are retried with growing delays. Meanwhile the queue fills up and
    /// the endpoint answers 503, so SDKs slow down by themselves (backpressure). Other errors drop the group,
    /// so one bad group can't block the queue forever.
    /// </summary>
    private async Task WriteWithRetryAsync(List<IngestionItem> group, CancellationToken stoppingToken)
    {
        var delay = TimeSpan.FromSeconds(1);
        while (true)
        {
            try
            {
                await WriteGroupAsync(group);
                return;
            }
            catch (NpgsqlException ex) when (ex.IsTransient)
            {
                logger.LogWarning(ex, "Database unavailable, retrying {Count} items in {Delay}.", group.Count, delay);
                await Task.Delay(delay, stoppingToken); // on shutdown this throws; the group is lost (ADR 0003)
                delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, MaxRetryDelay.Ticks));
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException)
            {
                logger.LogError(ex, "Dropped {Count} ingestion items after a non-transient error.", group.Count);
                return;
            }
        }
    }

    /// <summary>On shutdown, write what is still queued, within a time limit. Internal for tests.</summary>
    internal async Task DrainAsync()
    {
        using var timeout = new CancellationTokenSource(DrainTimeout);
        var drained = 0;
        try
        {
            while (!timeout.IsCancellationRequested && queue.Reader.TryPeek(out _))
            {
                var group = ReadGroup(queue.Reader);
                await WriteGroupAsync(group, timeout.Token);
                drained += group.Count;
            }
        }
        catch (Exception ex) when (ex is DbException or OperationCanceledException or InvalidOperationException)
        {
            logger.LogError(ex, "Could not write all queued ingestion items during shutdown.");
        }

        if (drained > 0)
        {
            logger.LogInformation("Wrote {Count} queued ingestion items during shutdown.", drained);
        }
    }

    /// <summary>
    /// Writes are not cancelled by the stopping token: a group that started is finished (bounded by the
    /// Npgsql command timeout), instead of being thrown away halfway.
    /// </summary>
    private async Task WriteGroupAsync(List<IngestionItem> group, CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<IngestionWriter>();
        var result = await writer.WriteAsync(group, ct);
        logger.LogDebug("Wrote {Written} ingestion items ({Skipped} skipped).", result.Written, result.Skipped);
    }

    private static List<IngestionItem> ReadGroup(ChannelReader<IngestionItem> reader)
    {
        var group = new List<IngestionItem>();
        while (group.Count < MaxGroupSize && reader.TryRead(out var item))
        {
            group.Add(item);
        }

        return group;
    }
}
