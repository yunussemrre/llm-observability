namespace LlmObservability.Sdk;

/// <summary>
/// Options for the LLM Observability SDK. Validated when the application starts: a missing or invalid
/// <see cref="Endpoint"/> or <see cref="ApiKey"/> stops the app with a clear error instead of losing data silently.
/// </summary>
public sealed class LlmObservabilityOptions
{
    /// <summary>Base URL of the LLM Observability server, e.g. <c>http://localhost:5080</c>. Required.</summary>
    public Uri? Endpoint { get; set; }

    /// <summary>
    /// Project API key (starts with <c>llmobs_</c>), sent in the <c>x-api-key</c> header. Required.
    /// Never hard-code it; load it from configuration, environment variables or user-secrets.
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// Whether prompts and responses are sent. Default <see langword="true"/>. Set to <see langword="false"/>
    /// when they may contain sensitive data: only metadata (model, tokens, latency, errors) is sent then.
    /// </summary>
    public bool CaptureContent { get; set; } = true;

    /// <summary>Most items sent in one request to the server. Default 100, at most 500.</summary>
    public int MaxBatchSize { get; set; } = 100;

    /// <summary>How often queued items are sent when the batch is not full yet. Default 2 seconds.</summary>
    public TimeSpan FlushInterval { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Most items kept in memory while waiting to be sent. Default 10,000. When full, the oldest items are
    /// dropped (and logged), so the SDK never grows without limit.
    /// </summary>
    public int MaxQueueSize { get; set; } = 10_000;
}
