using System.Text.Json;
using LlmObservability.Sdk.Export;
using Microsoft.Extensions.Logging;

namespace LlmObservability.Sdk;

/// <summary>Opens traces and keeps the current one in an <see cref="AsyncLocal{T}"/> (ADR 0006).</summary>
internal sealed class LlmTracer(TelemetryQueue queue, TimeProvider timeProvider, ILogger<LlmTracer> logger) : ILlmTracer
{
    public ILlmTrace StartTrace(
        string name,
        string? userId = null,
        string? sessionId = null,
        IEnumerable<string>? tags = null,
        IReadOnlyDictionary<string, object?>? metadata = null)
    {
        // A coding mistake, visible on the first run; not a runtime telemetry problem.
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var trace = new LlmTrace(
            this,
            TelemetryContract.Truncate(name, TelemetryContract.MaxNameLength)!,
            timeProvider.GetUtcNow(),
            timeProvider.GetTimestamp(),
            LlmTraceContext.Current)
        {
            UserId = TelemetryContract.Truncate(userId, TelemetryContract.MaxUserOrSessionIdLength),
            SessionId = TelemetryContract.Truncate(sessionId, TelemetryContract.MaxUserOrSessionIdLength),
            Tags = NormalizeTags(tags),
            Metadata = SerializeMetadata(metadata),
        };

        // StartTrace is synchronous on purpose: the value is set in the caller's own async context,
        // so it flows into everything the caller awaits or starts afterwards.
        LlmTraceContext.Current = trace;
        return trace;
    }

    /// <summary>Called once per trace, from <see cref="LlmTrace.Dispose"/>.</summary>
    internal void End(LlmTrace trace)
    {
        try
        {
            queue.Enqueue(new TraceItem
            {
                Id = trace.Id,
                Name = trace.Name,
                StartTime = trace.StartTime,
                EndTime = trace.StartTime + timeProvider.GetElapsedTime(trace.StartTimestamp),
                UserId = trace.UserId,
                SessionId = trace.SessionId,
                Tags = trace.Tags,
                Metadata = trace.Metadata,
            });
        }
#pragma warning disable CA1031 // Catch-all on purpose: ending a trace must never break the app.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            logger.LogWarning(ex, "Could not record a trace; it will not appear in LLM observability.");
        }
    }

    /// <summary>Empty tags are dropped and the rest cut to the server limits, so the trace is not rejected.</summary>
    private static string[]? NormalizeTags(IEnumerable<string>? tags)
    {
        if (tags is null)
        {
            return null;
        }

        var normalized = tags
            .Where(t => !string.IsNullOrEmpty(t))
            .Select(t => TelemetryContract.Truncate(t, TelemetryContract.MaxTagLength)!)
            .Distinct(StringComparer.Ordinal)
            .Take(TelemetryContract.MaxTags)
            .ToArray();
        return normalized.Length == 0 ? null : normalized;
    }

    /// <summary>Metadata as JSON. Serialized now, so later changes to the dictionary don't matter.</summary>
    private JsonElement? SerializeMetadata(IReadOnlyDictionary<string, object?>? metadata)
    {
        if (metadata is null || metadata.Count == 0)
        {
            return null;
        }

        try
        {
            return JsonSerializer.SerializeToElement(metadata, TelemetryContract.JsonOptions);
        }
        catch (Exception ex) when (ex is NotSupportedException or JsonException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Could not serialize trace metadata; the trace is recorded without it.");
            return null;
        }
    }
}

/// <summary>An open trace. Ends (once) when disposed.</summary>
internal sealed class LlmTrace(
    LlmTracer tracer, string name, DateTimeOffset startTime, long startTimestamp, LlmTrace? parent) : ILlmTrace
{
    private int _disposed;

    public Guid Id { get; } = Guid.CreateVersion7();

    public string Name { get; } = name;

    public DateTimeOffset StartTime { get; } = startTime;

    public long StartTimestamp { get; } = startTimestamp;

    /// <summary>The trace that was current when this one started; current again after this one ends.</summary>
    public LlmTrace? Parent { get; } = parent;

    public string? UserId { get; init; }

    public string? SessionId { get; init; }

    public IReadOnlyList<string>? Tags { get; init; }

    public JsonElement? Metadata { get; init; }

    public bool IsDisposed => Volatile.Read(ref _disposed) == 1;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return; // disposing twice records the trace once
        }

        // Only touch the context if this trace is the current one: disposing an outer trace before an inner
        // one must not end the inner one. Skip traces that already ended (out-of-order dispose).
        if (ReferenceEquals(LlmTraceContext.Current, this))
        {
            var previous = Parent;
            while (previous is { IsDisposed: true })
            {
                previous = previous.Parent;
            }

            LlmTraceContext.Current = previous;
        }

        tracer.End(this);
    }
}

/// <summary>The trace open in the current async flow, if any. Read by <see cref="ObservabilityChatClient"/>.</summary>
internal static class LlmTraceContext
{
    private static readonly AsyncLocal<LlmTrace?> _current = new();

    public static LlmTrace? Current
    {
        get => _current.Value;
        set => _current.Value = value;
    }
}
