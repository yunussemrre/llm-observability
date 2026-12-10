namespace LlmObservability.Server.Auth;

internal static class ApiKeyAuthenticationDefaults
{
    /// <summary>Name of the authentication scheme that validates the <c>x-api-key</c> header.</summary>
    public const string Scheme = "ApiKey";

    /// <summary>Authorization policy for SDK-facing endpoints (e.g. ingestion): a valid, non-revoked API key.</summary>
    public const string Policy = "ApiKey";
}

/// <summary>Claim types set for requests authenticated with an API key.</summary>
internal static class ApiKeyClaimTypes
{
    public const string ProjectId = "project_id";

    public const string ApiKeyId = "api_key_id";

    public const string KeyPrefix = "api_key_prefix";
}
