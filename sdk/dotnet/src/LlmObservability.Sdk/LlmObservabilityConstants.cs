namespace LlmObservability.Sdk;

/// <summary>
/// Single place for product-name-dependent strings used by the SDK.
/// </summary>
public static class LlmObservabilityConstants
{
    /// <summary>Default configuration section name, e.g. <c>"LlmObservability": { "ApiKey": "..." }</c>.</summary>
    public const string ConfigurationSection = "LlmObservability";

    /// <summary>HTTP header carrying the project API key on ingestion requests.</summary>
    public const string ApiKeyHeader = "x-api-key";

    /// <summary>SDK name reported to the server in every ingestion batch.</summary>
    public const string SdkName = "dotnet";

    /// <summary>Product token used in the User-Agent header.</summary>
    public const string UserAgentProduct = "llm-observability-dotnet";
}
