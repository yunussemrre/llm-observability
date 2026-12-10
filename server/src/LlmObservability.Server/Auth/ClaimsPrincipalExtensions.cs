using System.Security.Claims;

namespace LlmObservability.Server.Auth;

internal static class ClaimsPrincipalExtensions
{
    /// <summary>Project of the API key that authenticated this request.</summary>
    /// <exception cref="InvalidOperationException">The request was not authenticated with an API key.</exception>
    public static Guid GetProjectId(this ClaimsPrincipal user) => GetGuid(user, ApiKeyClaimTypes.ProjectId);

    public static Guid GetApiKeyId(this ClaimsPrincipal user) => GetGuid(user, ApiKeyClaimTypes.ApiKeyId);

    private static Guid GetGuid(ClaimsPrincipal user, string claimType) =>
        Guid.TryParse(user.FindFirstValue(claimType), out var value)
            ? value
            : throw new InvalidOperationException($"Claim '{claimType}' is missing. Is the endpoint protected by the API key policy?");
}
