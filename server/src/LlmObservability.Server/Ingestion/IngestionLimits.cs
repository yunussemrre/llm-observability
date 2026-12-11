namespace LlmObservability.Server.Ingestion;

/// <summary>Limits for POST /api/v1/ingest. String lengths match the database columns.</summary>
internal static class IngestionLimits
{
    public const int MaxBatchItems = 500;

    public const long MaxRequestBodyBytes = 5 * 1024 * 1024;

    public const int DefaultQueueCapacity = 10_000;

    /// <summary>Seconds a client should wait before retrying when the queue is full (Retry-After header).</summary>
    public const int RetryAfterSeconds = 5;

    public const int MaxNameLength = 200;

    public const int MaxUserOrSessionIdLength = 200;

    public const int MaxProviderLength = 100;

    public const int MaxModelLength = 200;

    public const int MaxTags = 50;

    public const int MaxTagLength = 200;

    public const int MaxErrorMessageLength = 10_000;
}
