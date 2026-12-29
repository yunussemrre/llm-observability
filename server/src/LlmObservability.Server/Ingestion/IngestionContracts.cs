using System.Text.Json;
using System.Text.Json.Serialization;
using LlmObservability.Server.Domain;

namespace LlmObservability.Server.Ingestion;

// ---- Wire format (request) --------------------------------------------------------------------
// Every field is nullable on purpose: missing fields are reported by IngestionValidator with a clear
// per-item reason instead of failing the whole request inside the JSON serializer.
// Times are strings so the validator can insist on an explicit UTC offset.

/// <summary>
/// Body of <c>POST /api/v1/ingest</c>. The endpoint parses items one by one itself (so one bad item
/// doesn't fail the batch); this type describes the contract in the OpenAPI document.
/// </summary>
internal sealed class IngestionRequestDto
{
    /// <summary>Which SDK sent the batch (optional, for diagnostics).</summary>
    public SdkInfoDto? Sdk { get; init; }

    /// <summary>1 to 500 traces and observations, in any order.</summary>
    public required IReadOnlyList<BatchItemDto> Batch { get; init; }
}

internal sealed class SdkInfoDto
{
    /// <summary>e.g. "dotnet".</summary>
    public string? Name { get; init; }

    public string? Version { get; init; }
}

/// <summary>One batch item. The <c>type</c> field says whether it is a trace or an observation.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(TraceItemDto), "trace")]
[JsonDerivedType(typeof(ObservationItemDto), "observation")]
internal abstract class BatchItemDto;

/// <summary>A unit of work (e.g. one user request). Times need an explicit UTC offset, e.g. <c>2026-12-09T09:00:00Z</c>.</summary>
internal sealed class TraceItemDto : BatchItemDto
{
    public Guid? Id { get; init; }

    public string? Name { get; init; }

    public string? StartTime { get; init; }

    public string? EndTime { get; init; }

    public string? UserId { get; init; }

    public string? SessionId { get; init; }

    public string[]? Tags { get; init; }

    public JsonElement? Metadata { get; init; }
}

/// <summary>One step inside a trace, usually an LLM call. May arrive before its trace.</summary>
internal sealed class ObservationItemDto : BatchItemDto
{
    public Guid? Id { get; init; }

    public Guid? TraceId { get; init; }

    public Guid? ParentObservationId { get; init; }

    public string? ObservationType { get; init; }

    public string? Name { get; init; }

    public string? StartTime { get; init; }

    public string? EndTime { get; init; }

    public string? Provider { get; init; }

    public string? Model { get; init; }

    public JsonElement? Input { get; init; }

    public JsonElement? Output { get; init; }

    public JsonElement? ModelParameters { get; init; }

    public UsageDto? Usage { get; init; }

    /// <summary>Optional cost in USD. When sent it overrides the server's price-table calculation.</summary>
    public decimal? Cost { get; init; }

    public string? Status { get; init; }

    public string? ErrorMessage { get; init; }

    public JsonElement? Metadata { get; init; }
}

internal sealed class UsageDto
{
    public long? InputTokens { get; init; }

    public long? OutputTokens { get; init; }
}

// ---- Wire format (response) -------------------------------------------------------------------

/// <summary>Body of the 202 response. Rejected items will fail again if resent, so SDKs log and drop them.</summary>
internal sealed record IngestionResponse(int Accepted, IReadOnlyList<RejectedItem> Rejected);

/// <param name="Index">Position in the batch, so items without a valid id can still be identified.</param>
/// <param name="Id">The item's id as sent, if any.</param>
/// <param name="Reason">Why the item was rejected.</param>
internal sealed record RejectedItem(int Index, string? Id, string Reason);

// ---- Queue items (validated, ready to persist) -----------------------------------------------

/// <summary>A validated batch item, already mapped to an entity with the caller's project id.</summary>
internal abstract record IngestionItem;

internal sealed record TraceIngestionItem(Trace Trace) : IngestionItem;

internal sealed record ObservationIngestionItem(Observation Observation) : IngestionItem;
