using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace LlmObservability.Sdk.Export;

/// <summary>
/// Bounded in-memory buffer between the instrumented chat client (writer) and the background exporter (reader).
/// Never blocks and never throws: when full, the OLDEST item is dropped, so the app's memory stays bounded and
/// the newest data (usually the most interesting) is kept.
/// </summary>
internal sealed class TelemetryQueue
{
    private static readonly TimeSpan DropWarningInterval = TimeSpan.FromSeconds(30);

    private readonly Channel<TelemetryItem> _channel;
    private readonly ILogger _logger;
    private readonly TimeProvider _timeProvider;
    private long _dropped;
    private long _lastWarningTimestamp;

    public TelemetryQueue(int capacity, ILogger<TelemetryQueue> logger, TimeProvider timeProvider)
    {
        _logger = logger;
        _timeProvider = timeProvider;
        _channel = Channel.CreateBounded<TelemetryItem>(
            new BoundedChannelOptions(capacity) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true },
            itemDropped: _ => OnDropped());
    }

    public ChannelReader<TelemetryItem> Reader => _channel.Reader;

    /// <summary>Total items dropped because the queue was full.</summary>
    public long DroppedCount => Interlocked.Read(ref _dropped);

    public void Enqueue(TelemetryItem item) => _channel.Writer.TryWrite(item); // DropOldest: always succeeds

    private void OnDropped()
    {
        var dropped = Interlocked.Increment(ref _dropped);

        // One warning per interval instead of one per item: a full queue would otherwise flood the app's logs.
        var now = _timeProvider.GetTimestamp();
        var last = Interlocked.Read(ref _lastWarningTimestamp);
        if ((last == 0 || _timeProvider.GetElapsedTime(last, now) >= DropWarningInterval)
            && Interlocked.CompareExchange(ref _lastWarningTimestamp, now, last) == last)
        {
            _logger.LogWarning(
                "LLM observability queue is full; dropped the oldest items ({Dropped} so far). Is the server reachable?",
                dropped);
        }
    }
}
