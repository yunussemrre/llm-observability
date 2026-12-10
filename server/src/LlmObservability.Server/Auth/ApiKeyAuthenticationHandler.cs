using System.Data.Common;
using System.Security.Claims;
using System.Text.Encodings.Web;
using LlmObservability.Server.ApiKeys;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace LlmObservability.Server.Auth;

/// <summary>
/// Authenticates SDK requests by the project API key in the <c>x-api-key</c> header.
/// On success the request user carries the project id and API key id as claims.
/// </summary>
/// <remarks>The key itself is never logged. All failures look the same to the caller (plain 401).</remarks>
internal sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    ApiKeyService apiKeys)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggerFactory, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ServerConstants.ApiKeyHeader, out var values) || values.Count == 0)
        {
            // Not an API key request. Lets other schemes (e.g. the dashboard cookie, #9) handle it.
            return AuthenticateResult.NoResult();
        }

        var apiKey = await apiKeys.FindActiveAsync(values.ToString(), Context.RequestAborted);
        if (apiKey is null)
        {
            Logger.LogInformation("Rejected request with an invalid or revoked API key.");
            return AuthenticateResult.Fail("Invalid API key.");
        }

        try
        {
            await apiKeys.TouchLastUsedAsync(apiKey, Context.RequestAborted);
        }
        catch (DbException ex)
        {
            // Bookkeeping only: a failed LastUsedAt write must not reject an otherwise valid request.
            Logger.LogWarning(ex, "Could not update LastUsedAt for API key {ApiKeyId}.", apiKey.Id);
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(ApiKeyClaimTypes.ProjectId, apiKey.ProjectId.ToString()),
                new Claim(ApiKeyClaimTypes.ApiKeyId, apiKey.Id.ToString()),
                new Claim(ApiKeyClaimTypes.KeyPrefix, apiKey.KeyPrefix),
            ],
            Scheme.Name);

        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
