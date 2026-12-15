using System.Text.Json;
using System.Text.Json.Serialization;

namespace LlmObservability.Sdk.Export;

// Wire format of POST /api/v1/ingest batch items. Field names and values must match the server's
// IngestionValidator. Times are DateTimeOffset in UTC, serialized with an explicit offset.

/// <summary>One item of an ingestion batch; <c>type</c> says which kind.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(TraceItem), "trace")]
[JsonDerivedType(typeof(ObservationItem), "observation")]
internal abstract record TelemetryItem
{
    /// <summary>Client-generated UUIDv7, so a resent item is not stored twice (ADR 0004).</summary>
    public required Guid Id { get; init; }
}

internal sealed record TraceItem : TelemetryItem
{
    public string? Name { get; init; }

    public required DateTimeOffset StartTime { get; init; }

    public DateTimeOffset? EndTime { get; init; }

    public string? UserId { get; init; }

    public string? SessionId { get; init; }

    public IReadOnlyList<string>? Tags { get; init; }

    public JsonElement? Metadata { get; init; }
}

internal sealed record ObservationItem : TelemetryItem
{
    public required Guid TraceId { get; init; }

    public Guid? ParentObservationId { get; init; }

    /// <summary>"generation" (an LLM call), "span" or "event".</summary>
    public required string ObservationType { get; init; }

    public string? Name { get; init; }

    public required DateTimeOffset StartTime { get; init; }

    public DateTimeOffset? EndTime { get; init; }

    public string? Provider { get; init; }

    public string? Model { get; init; }

    public JsonElement? Input { get; init; }

    public JsonElement? Output { get; init; }

    public JsonElement? ModelParameters { get; init; }

    public UsageItem? Usage { get; init; }

    /// <summary>"success" or "error".</summary>
    public required string Status { get; init; }

    public string? ErrorMessage { get; init; }
}

internal sealed record UsageItem(long? InputTokens, long? OutputTokens);

/// <summary>Body of <c>POST /api/v1/ingest</c>.</summary>
internal sealed record IngestionRequest(SdkInfo Sdk, IReadOnlyList<TelemetryItem> Batch);

internal sealed record SdkInfo(string Name, string Version);

/// <summary>Body of the 202 response. Rejected items would fail again if resent, so they are logged and dropped.</summary>
internal sealed record IngestionResponse(int Accepted, IReadOnlyList<RejectedItem>? Rejected);

internal sealed record RejectedItem(int Index, string? Id, string Reason);

/// <summary>Values and limits shared with the server's ingestion contract.</summary>
internal static class TelemetryContract
{
    public const string Generation = "generation";
    public const string Success = "success";
    public const string Error = "error";

    /// <summary>Relative to the configured endpoint.</summary>
    public const string IngestPath = "api/v1/ingest";

    // Longer values would make the server reject the whole item, so they are cut before sending.
    public const int MaxNameLength = 200;
    public const int MaxUserOrSessionIdLength = 200;
    public const int MaxTags = 50;
    public const int MaxTagLength = 200;
    public const int MaxProviderLength = 100;
    public const int MaxModelLength = 200;
    public const int MaxErrorMessageLength = 10_000;

    /// <summary>camelCase names, no null fields (smaller payloads).</summary>
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string? Truncate(string? value, int maxLength) =>
        value is null || value.Length <= maxLength ? value : value[..maxLength];
}
