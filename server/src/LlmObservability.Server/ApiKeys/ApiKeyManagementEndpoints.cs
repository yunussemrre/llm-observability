using LlmObservability.Server.Auth;
using LlmObservability.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.ApiKeys;

/// <summary>Dashboard side of API keys (roadmap #26): list, create (full key shown once) and revoke.</summary>
internal static class ApiKeyManagementEndpoints
{
    public const int MaxNameLength = 100;

    public static IEndpointRouteBuilder MapApiKeyManagementEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/projects/{projectId:guid}/api-keys", ListAsync)
            .RequireAuthorization(AdminAuthenticationDefaults.Policy)
            .WithTags("API keys")
            .WithSummary("List the API keys of a project")
            .WithDescription("Newest first, revoked keys included. Only the display prefix is returned, never the key itself.")
            .Produces<IReadOnlyList<ApiKeyListItem>>()
            .Produces(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost("/api/v1/projects/{projectId:guid}/api-keys", CreateAsync)
            .RequireAuthorization(AdminAuthenticationDefaults.Policy)
            .WithTags("API keys")
            .WithSummary("Create an API key")
            .WithDescription(
                "The response holds the full key in `key`. It is returned only here: the server stores a hash and cannot " +
                "show it again.")
            .Accepts<CreateApiKeyRequest>("application/json")
            .Produces<CreatedApiKeyResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapDelete("/api/v1/projects/{projectId:guid}/api-keys/{keyId:guid}", RevokeAsync)
            .RequireAuthorization(AdminAuthenticationDefaults.Policy)
            .WithTags("API keys")
            .WithSummary("Revoke an API key")
            .WithDescription("The key stops working at once. Revoking an already revoked key succeeds and changes nothing.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> ListAsync(AppDbContext db, Guid projectId, CancellationToken ct)
    {
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct))
        {
            return NotFound("Project not found.");
        }

        var keys = await db.ApiKeys.AsNoTracking()
            .Where(k => k.ProjectId == projectId)
            .OrderByDescending(k => k.CreatedAt)
            .ThenByDescending(k => k.Id)
            .Select(k => new ApiKeyListItem(k.Id, k.Name, k.KeyPrefix, k.CreatedAt, k.LastUsedAt, k.RevokedAt))
            .ToListAsync(ct);

        return Results.Ok(keys);
    }

    private static async Task<IResult> CreateAsync(
        AppDbContext db, ApiKeyService keys, Guid projectId, CreateApiKeyRequest? request, CancellationToken ct)
    {
        var name = request?.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                detail: $"'name' is required and at most {MaxNameLength} characters.");
        }

        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct))
        {
            return NotFound("Project not found.");
        }

        var created = await keys.CreateAsync(projectId, name, ct);
        var key = created.ApiKey;
        return Results.Created(
            $"/api/v1/projects/{projectId}/api-keys/{key.Id}",
            new CreatedApiKeyResponse(key.Id, key.Name, key.KeyPrefix, key.CreatedAt, created.PlainKey));
    }

    private static async Task<IResult> RevokeAsync(
        AppDbContext db, ApiKeyService keys, Guid projectId, Guid keyId, CancellationToken ct)
    {
        // The key must belong to the project in the URL, so one project's page cannot revoke another's key.
        if (!await db.ApiKeys.AnyAsync(k => k.Id == keyId && k.ProjectId == projectId, ct))
        {
            return NotFound("API key not found.");
        }

        await keys.RevokeAsync(keyId, ct);
        return Results.NoContent();
    }

    private static IResult NotFound(string detail) =>
        Results.Problem(statusCode: StatusCodes.Status404NotFound, detail: detail);
}

internal sealed record CreateApiKeyRequest(string? Name);

internal sealed record ApiKeyListItem(
    Guid Id, string Name, string KeyPrefix, DateTime CreatedAt, DateTime? LastUsedAt, DateTime? RevokedAt);

internal sealed record CreatedApiKeyResponse(Guid Id, string Name, string KeyPrefix, DateTime CreatedAt, string Key);
