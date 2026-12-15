using System.Text.Json;
using LlmObservability.Sdk.Export;
using LlmObservability.Sdk.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace LlmObservability.Sdk.Tests.Export;

public sealed class TelemetryQueueAndWireFormatTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Full_queue_drops_the_oldest_items_and_counts_them()
    {
        var queue = new TelemetryQueue(2, NullLogger<TelemetryQueue>.Instance, new ManualTimeProvider(T0));
        var items = Enumerable.Range(0, 3).Select(_ => Trace()).ToList();

        items.ForEach(queue.Enqueue);

        Assert.True(queue.Reader.TryRead(out var first));
        Assert.True(queue.Reader.TryRead(out var second));
        Assert.Equal([items[1], items[2]], [first!, second!]);
        Assert.Equal(1, queue.DroppedCount);
    }

    [Fact]
    public void Observation_serializes_to_the_server_contract()
    {
        TelemetryItem item = new ObservationItem
        {
            Id = Guid.CreateVersion7(),
            TraceId = Guid.CreateVersion7(),
            ObservationType = TelemetryContract.Generation,
            StartTime = T0,
            Model = "gpt-4o-mini",
            Usage = new UsageItem(10, 20),
            Status = TelemetryContract.Success,
        };

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(item, TelemetryContract.JsonOptions));
        var root = json.RootElement;

        Assert.Equal("observation", root.GetProperty("type").GetString());
        Assert.Equal("generation", root.GetProperty("observationType").GetString());
        Assert.Equal("2026-12-15T10:00:00+00:00", root.GetProperty("startTime").GetString()); // explicit offset
        Assert.Equal(10, root.GetProperty("usage").GetProperty("inputTokens").GetInt64());
        Assert.Equal("success", root.GetProperty("status").GetString());
        Assert.False(root.TryGetProperty("parentObservationId", out _)); // nulls are left out
    }

    private static TraceItem Trace() => new() { Id = Guid.CreateVersion7(), StartTime = T0 };
}
