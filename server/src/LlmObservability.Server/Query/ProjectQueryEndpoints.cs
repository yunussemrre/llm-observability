using LlmObservability.Server.Auth;
using LlmObservability.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.Query;

internal static class ProjectQueryEndpoints
{
    public static IEndpointRouteBuilder MapProjectQueryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/projects", ListProjectsAsync)
            .RequireAuthorization(AdminAuthenticationDefaults.Policy)
            .WithTags("Projects")
            .WithSummary("List the projects")
            .WithDescription("Oldest first. The dashboard needs the project id for every trace query.")
            .Produces<IReadOnlyList<ProjectListItem>>()
            .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static async Task<IResult> ListProjectsAsync(AppDbContext db, CancellationToken ct)
    {
        var projects = await db.Projects.AsNoTracking()
            .OrderBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .Select(p => new ProjectListItem(p.Id, p.Name, p.CreatedAt))
            .ToListAsync(ct);

        return Results.Ok(projects);
    }
}

internal sealed record ProjectListItem(Guid Id, string Name, DateTime CreatedAt);
