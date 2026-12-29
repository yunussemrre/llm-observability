namespace LlmObservability.Server;

/// <summary>
/// Single place for product-name-dependent strings on the server side.
/// Keep in sync with <c>LlmObservabilityConstants</c> in the SDK.
/// </summary>
internal static class ServerConstants
{
    public const string ServiceName = "llm-observability-server";

    /// <summary>Human-readable product name (same as <c>ProductDisplayName</c> in Directory.Build.props).</summary>
    public const string DisplayName = "LLM Observability";

    /// <summary>Name under <c>ConnectionStrings</c>, e.g. env var <c>ConnectionStrings__Postgres</c>.</summary>
    public const string ConnectionStringName = "Postgres";

    /// <summary>
    /// Config switch: apply pending EF Core migrations when the server starts.
    /// Off by default, on in Development and in the self-host Docker setup (env var <c>Database__MigrateOnStartup</c>).
    /// </summary>
    public const string MigrateOnStartupKey = "Database:MigrateOnStartup";

    /// <summary>
    /// Config switch: on an empty database, create a "Default" project. On in Development and in the self-host Docker setup.
    /// </summary>
    public const string BootstrapDefaultProjectKey = "Bootstrap:CreateDefaultProject";

    /// <summary>
    /// Config switch (dev only): also create an API key for the default project and print it once. Never turn it on in
    /// Docker: container output is stored in log files.
    /// </summary>
    public const string BootstrapPrintApiKeyKey = "Bootstrap:PrintApiKey";

    /// <summary>Config key for the ingestion queue size (items). Env var: <c>Ingestion__QueueCapacity</c>.</summary>
    public const string IngestionQueueCapacityKey = "Ingestion:QueueCapacity";

    /// <summary>
    /// Every API key starts with this, so leaked keys are easy to recognize (and to detect with secret scanners).
    /// </summary>
    public const string ApiKeyPrefix = "llmobs_";

    /// <summary>HTTP header carrying the project API key on ingestion requests.</summary>
    public const string ApiKeyHeader = "x-api-key";

    /// <summary>Name of the dashboard session cookie.</summary>
    public const string AdminCookieName = "llmobs_session";
}
