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

    /// <summary>Every project API key issued by the server starts with this.</summary>
    public const string ApiKeyPrefix = "llmobs_";

    /// <summary>Most items the server accepts in one ingestion request.</summary>
    public const int ServerMaxBatchSize = 500;

    /// <summary>SDK name reported to the server in every ingestion batch.</summary>
    public const string SdkName = "dotnet";

    /// <summary>
    /// Name of the SDK's <see cref="System.Net.Http.HttpClient"/>. Use it to add a proxy or handlers:
    /// <c>services.AddHttpClient(LlmObservabilityConstants.HttpClientName).ConfigurePrimaryHttpMessageHandler(...)</c>.
    /// </summary>
    public const string HttpClientName = "LlmObservability";

    /// <summary>Product token used in the User-Agent header.</summary>
    public const string UserAgentProduct = "llm-observability-dotnet";
}
