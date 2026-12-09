namespace LlmObservability.Server.Domain;

/// <summary>
/// One step inside a trace. In the MVP this is mostly an LLM call (<see cref="ObservationType.Generation"/>).
/// Observations form a tree through <see cref="ParentObservationId"/>.
/// </summary>
public sealed class Observation
{
    public Guid Id { get; set; }

    public Guid TraceId { get; set; }

    public Trace? Trace { get; set; }

    /// <summary>Copied from the trace so per-project metrics don't need a join.</summary>
    public Guid ProjectId { get; set; }

    /// <summary>No foreign key on purpose: the parent may arrive in a later batch (see ADR 0008).</summary>
    public Guid? ParentObservationId { get; set; }

    public ObservationType Type { get; set; }

    public string? Name { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime? EndTime { get; set; }

    public long? DurationMs { get; set; }

    /// <summary>e.g. "openai", "azure-openai", "ollama".</summary>
    public string? Provider { get; set; }

    public string? Model { get; set; }

    /// <summary>Prompt messages as JSON (jsonb). Null when content capture is disabled.</summary>
    public string? Input { get; set; }

    /// <summary>Model output as JSON (jsonb).</summary>
    public string? Output { get; set; }

    /// <summary>temperature, max_tokens, ... as JSON (jsonb).</summary>
    public string? ModelParameters { get; set; }

    public long? InputTokens { get; set; }

    public long? OutputTokens { get; set; }

    public long? TotalTokens { get; set; }

    public decimal? Cost { get; set; }

    public string CostCurrency { get; set; } = "USD";

    public ObservationStatus Status { get; set; } = ObservationStatus.Success;

    public string? ErrorMessage { get; set; }

    public string? Metadata { get; set; }
}
