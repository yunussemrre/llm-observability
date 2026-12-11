using System.Threading.Channels;

namespace LlmObservability.Server.Ingestion;

/// <summary>
/// Bounded in-memory queue between the ingestion endpoint (writer) and <see cref="IngestionWorker"/> (reader).
/// See ADR 0003. Bounded on purpose: under overload we answer 503 instead of growing memory without limit.
/// </summary>
internal sealed class IngestionQueue(int capacity)
{
    private readonly Channel<IngestionItem> _channel = Channel.CreateBounded<IngestionItem>(
        new BoundedChannelOptions(capacity)
        {
            // With TryWrite, "Wait" means: report failure when full. (The Drop* modes would lose data silently.)
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
        });

    public ChannelReader<IngestionItem> Reader => _channel.Reader;

    /// <summary>
    /// Adds the items without waiting. Returns false as soon as the queue is full.
    /// Items written before that stay queued. That's safe: the client retries the whole batch, and
    /// client-generated ids make the database writes idempotent (ADR 0004), so nothing is duplicated.
    /// </summary>
    public bool TryEnqueue(IReadOnlyList<IngestionItem> items)
    {
        foreach (var item in items)
        {
            if (!_channel.Writer.TryWrite(item))
            {
                return false;
            }
        }

        return true;
    }
}
