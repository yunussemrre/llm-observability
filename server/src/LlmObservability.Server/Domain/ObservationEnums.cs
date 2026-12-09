namespace LlmObservability.Server.Domain;

/// <summary>Kind of step. Stored as a string column so new values don't need a DB enum migration.</summary>
public enum ObservationType
{
    /// <summary>An LLM call.</summary>
    Generation,

    /// <summary>A timed step that is not an LLM call (e.g. retrieval).</summary>
    Span,

    /// <summary>A point-in-time event without duration.</summary>
    Event,
}

public enum ObservationStatus
{
    Success,
    Error,
}
