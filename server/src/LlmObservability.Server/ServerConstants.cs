namespace LlmObservability.Server;

/// <summary>
/// Single place for product-name-dependent strings on the server side.
/// Keep in sync with <c>LlmObservabilityConstants</c> in the SDK.
/// </summary>
internal static class ServerConstants
{
    public const string ServiceName = "llm-observability-server";

    /// <summary>Name under <c>ConnectionStrings</c>, e.g. env var <c>ConnectionStrings__Postgres</c>.</summary>
    public const string ConnectionStringName = "Postgres";

    /// <summary>HTTP header carrying the project API key on ingestion requests.</summary>
    public const string ApiKeyHeader = "x-api-key";
}
