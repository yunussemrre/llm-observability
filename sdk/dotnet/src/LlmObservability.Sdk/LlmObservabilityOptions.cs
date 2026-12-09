namespace LlmObservability.Sdk;

/// <summary>
/// Options for the LLM Observability SDK.
/// </summary>
/// <remarks>Members are added in the SDK milestone (H2); this type exists so the package shape is in place.</remarks>
public sealed class LlmObservabilityOptions
{
    /// <summary>Base URL of the LLM Observability server, e.g. <c>http://localhost:5080</c>.</summary>
    public Uri? Endpoint { get; set; }

    /// <summary>Project API key sent in the <c>x-api-key</c> header. Never hard-code it; load it from configuration or user-secrets.</summary>
    public string? ApiKey { get; set; }
}
