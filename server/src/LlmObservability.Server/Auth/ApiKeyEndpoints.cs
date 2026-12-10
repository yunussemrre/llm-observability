using System.Security.Claims;

namespace LlmObservability.Server.Auth;

internal static class ApiKeyEndpoints
{
    /// <summary>
    /// <c>GET /api/v1/auth/api-key</c>: tells the caller which project its key belongs to.
    /// Lets the SDK verify its configuration at startup and users test a key with curl.
    /// </summary>
    public static IEndpointRouteBuilder MapApiKeyEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/auth/api-key", (ClaimsPrincipal user) => new ApiKeyInfoResponse(
                ProjectId: user.GetProjectId(),
                ApiKeyId: user.GetApiKeyId(),
                KeyPrefix: user.FindFirstValue(ApiKeyClaimTypes.KeyPrefix)!))
            .RequireAuthorization(ApiKeyAuthenticationDefaults.Policy);

        return app;
    }
}

internal sealed record ApiKeyInfoResponse(Guid ProjectId, Guid ApiKeyId, string KeyPrefix);
