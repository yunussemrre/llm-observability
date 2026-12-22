using System.Text.Json;
using LlmObservability.Server.Auth;
using LlmObservability.Server.Data;
using LlmObservability.Server.Domain;
using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.Query;

internal static class TraceQueryEndpoints
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;

    public static IEndpointRouteBuilder MapTraceQueryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/traces", ListTracesAsync)
            .RequireAuthorization(AdminAuthenticationDefaults.Policy)
            .WithTags("Traces")
            .WithSummary("List the traces of a project")
            .WithDescription(
                "Newest first. Filters: `from` (inclusive) / `to` (exclusive) on the start time, `model` (exact; at least " +
                "one observation used it), `status` (`success` or `error`), `search` (case-insensitive text in name, user " +
                "id or session id). Pagination is cursor based: pass `nextCursor` of the previous page as `cursor`.")
            .Produces<TraceListResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        app.MapGet("/api/v1/traces/{id:guid}", GetTraceAsync)
            .RequireAuthorization(AdminAuthenticationDefaults.Policy)
            .WithTags("Traces")
            .WithSummary("Get one trace with its observation tree")
            .WithDescription(
                "Observations are nested by `parentObservationId` (siblings ordered by start time). An observation whose " +
                "parent is unknown (not received yet, or in another trace) is shown at the top level. Input, output, " +
                "parameters and metadata are returned as JSON, not as text.")
            .Produces<TraceDetailResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> GetTraceAsync(AppDbContext db, Guid id, Guid? projectId, CancellationToken ct)
    {
        if (projectId is null)
        {
            return Bad("'projectId' is required.");
        }

        var trace = await db.Traces.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id && t.ProjectId == projectId, ct);
        if (trace is null)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound, detail: "Trace not found.");
        }

        var observations = await db.Observations.AsNoTracking()
            .Where(o => o.TraceId == id && o.ProjectId == projectId)
            .OrderBy(o => o.StartTime)
            .ThenBy(o => o.Id)
            .ToListAsync(ct);

        return Results.Ok(new TraceDetailResponse(
            trace.Id,
            trace.Name,
            trace.StartTime,
            trace.EndTime,
            trace.DurationMs,
            trace.UserId,
            trace.SessionId,
            trace.Tags,
            ParseJson(trace.Metadata),
            trace.TotalInputTokens,
            trace.TotalOutputTokens,
            trace.TotalCost,
            trace.HasError,
            BuildTree(observations)));
    }

    /// <summary>
    /// Nests observations under their parent. Observations are already ordered by start time, so siblings keep
    /// that order. A missing parent (ADR 0008) or a loop makes an observation a root instead of losing it.
    /// </summary>
    internal static List<ObservationNode> BuildTree(List<Observation> observations)
    {
        var nodes = observations.ToDictionary(o => o.Id, ToNode);
        var parents = observations.ToDictionary(o => o.Id, o => o.ParentObservationId);
        var roots = new List<ObservationNode>();

        foreach (var observation in observations)
        {
            var node = nodes[observation.Id];
            if (observation.ParentObservationId is { } parentId
                && parentId != observation.Id
                && nodes.TryGetValue(parentId, out var parent)
                && !IsAncestor(observation.Id, parentId, parents))
            {
                parent.Children.Add(node);
            }
            else
            {
                roots.Add(node);
            }
        }

        return roots;
    }

    /// <summary>True if <paramref name="candidate"/> is an ancestor of <paramref name="start"/>: linking would make a loop.</summary>
    private static bool IsAncestor(Guid candidate, Guid start, Dictionary<Guid, Guid?> parents)
    {
        var visited = new HashSet<Guid>();
        for (Guid? current = start; current is { } id && visited.Add(id); current = parents.GetValueOrDefault(id))
        {
            if (id == candidate)
            {
                return true;
            }
        }

        return false;
    }

    private static ObservationNode ToNode(Observation o) => new(
        o.Id,
        o.ParentObservationId,
        Lower(o.Type.ToString()),
        o.Name,
        o.StartTime,
        o.EndTime,
        o.DurationMs,
        o.Provider,
        o.Model,
        ParseJson(o.Input),
        ParseJson(o.Output),
        ParseJson(o.ModelParameters),
        o.InputTokens,
        o.OutputTokens,
        o.TotalTokens,
        o.Cost,
        o.CostCurrency,
        Lower(o.Status.ToString()),
        o.ErrorMessage,
        ParseJson(o.Metadata),
        []);

#pragma warning disable CA1308 // Lowercase is the wire format ("generation", "error"), not a normalization for comparing.
    private static string Lower(string value) => value.ToLowerInvariant();
#pragma warning restore CA1308

    /// <summary>jsonb columns are text in the entity; the API returns them as real JSON.</summary>
    private static JsonElement? ParseJson(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static async Task<IResult> ListTracesAsync(
        AppDbContext db,
        Guid? projectId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        string? model,
        string? status,
        string? search,
        int? limit,
        string? cursor,
        CancellationToken ct)
    {
        if (projectId is null)
        {
            return Bad("'projectId' is required.");
        }

        var pageSize = limit ?? DefaultLimit;
        if (pageSize is < 1 or > MaxLimit)
        {
            return Bad($"'limit' must be between 1 and {MaxLimit}.");
        }

        if (from is not null && to is not null && from >= to)
        {
            return Bad("'from' must be earlier than 'to'.");
        }

        bool? hasError = null;
        if (!string.IsNullOrEmpty(status))
        {
            if (status.Equals("error", StringComparison.OrdinalIgnoreCase))
            {
                hasError = true;
            }
            else if (status.Equals("success", StringComparison.OrdinalIgnoreCase))
            {
                hasError = false;
            }
            else
            {
                return Bad("'status' must be 'success' or 'error'.");
            }
        }

        TraceListCursor? after = null;
        if (!string.IsNullOrEmpty(cursor))
        {
            if (!TraceListCursor.TryDecode(cursor, out var decoded))
            {
                return Bad("'cursor' is not valid.");
            }

            after = decoded;
        }

        var query = db.Traces.AsNoTracking().Where(t => t.ProjectId == projectId);

        if (from is { } fromTime)
        {
            var fromUtc = fromTime.UtcDateTime;
            query = query.Where(t => t.StartTime >= fromUtc);
        }

        if (to is { } toTime)
        {
            var toUtc = toTime.UtcDateTime;
            query = query.Where(t => t.StartTime < toUtc);
        }

        if (!string.IsNullOrEmpty(model))
        {
            query = query.Where(t => db.Observations.Any(o => o.TraceId == t.Id && o.Model == model));
        }

        if (hasError is { } error)
        {
            query = query.Where(t => t.HasError == error);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{EscapeLike(search.Trim())}%";
            query = query.Where(t =>
                EF.Functions.ILike(t.Name!, pattern, LikeEscape)
                || EF.Functions.ILike(t.UserId!, pattern, LikeEscape)
                || EF.Functions.ILike(t.SessionId!, pattern, LikeEscape));
        }

        if (after is { } position)
        {
            var (startTime, id) = (position.StartTime, position.Id);
            query = query.Where(t => t.StartTime < startTime || (t.StartTime == startTime && t.Id.CompareTo(id) < 0));
        }

        // One extra row tells whether another page exists, without a COUNT query.
        var rows = await query
            .OrderByDescending(t => t.StartTime)
            .ThenByDescending(t => t.Id)
            .Take(pageSize + 1)
            .Select(t => new TraceListItem(
                t.Id,
                t.Name,
                t.StartTime,
                t.EndTime,
                t.DurationMs,
                t.UserId,
                t.SessionId,
                t.Tags,
                t.TotalInputTokens,
                t.TotalOutputTokens,
                t.TotalCost,
                t.HasError))
            .ToListAsync(ct);

        string? nextCursor = null;
        if (rows.Count > pageSize)
        {
            rows.RemoveAt(pageSize);
            var last = rows[^1];
            nextCursor = new TraceListCursor(last.StartTime, last.Id).Encode();
        }

        return Results.Ok(new TraceListResponse(rows, nextCursor));
    }

    private const string LikeEscape = "\\";

    /// <summary>Makes the user's text match literally: <c>%</c>, <c>_</c> and the escape character itself.</summary>
    private static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    private static IResult Bad(string detail) =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: detail);
}

/// <summary>One trace in the list. Input/output are not included: they can be large (see the detail endpoint).</summary>
internal sealed record TraceListItem(
    Guid Id,
    string? Name,
    DateTime StartTime,
    DateTime? EndTime,
    long? DurationMs,
    string? UserId,
    string? SessionId,
    string[] Tags,
    long TotalInputTokens,
    long TotalOutputTokens,
    decimal TotalCost,
    bool HasError);

/// <param name="Items">The traces of this page, newest first.</param>
/// <param name="NextCursor">Pass as <c>cursor</c> to get the next page. Null on the last page.</param>
internal sealed record TraceListResponse(IReadOnlyList<TraceListItem> Items, string? NextCursor);

internal sealed record TraceDetailResponse(
    Guid Id,
    string? Name,
    DateTime StartTime,
    DateTime? EndTime,
    long? DurationMs,
    string? UserId,
    string? SessionId,
    string[] Tags,
    JsonElement? Metadata,
    long TotalInputTokens,
    long TotalOutputTokens,
    decimal TotalCost,
    bool HasError,
    IReadOnlyList<ObservationNode> Observations);

/// <summary>An observation with its children. <c>Type</c>: generation, span, event. <c>Status</c>: success, error.</summary>
internal sealed record ObservationNode(
    Guid Id,
    Guid? ParentObservationId,
    string Type,
    string? Name,
    DateTime StartTime,
    DateTime? EndTime,
    long? DurationMs,
    string? Provider,
    string? Model,
    JsonElement? Input,
    JsonElement? Output,
    JsonElement? ModelParameters,
    long? InputTokens,
    long? OutputTokens,
    long? TotalTokens,
    decimal? Cost,
    string CostCurrency,
    string Status,
    string? ErrorMessage,
    JsonElement? Metadata,
    List<ObservationNode> Children);
