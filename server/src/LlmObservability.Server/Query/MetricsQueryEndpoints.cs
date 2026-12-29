using LlmObservability.Server.Auth;
using LlmObservability.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.Query;

/// <summary>
/// Dashboard numbers (roadmap #24). Plain SQL on purpose: <c>percentile_cont</c> and per-day grouping read better
/// there than as LINQ. Every query is filtered by project and time range first.
/// </summary>
internal static class MetricsQueryEndpoints
{
    public static readonly TimeSpan DefaultRange = TimeSpan.FromDays(30);
    public const int DefaultTopTraces = 10;
    public const int MaxTopTraces = 50;
    public const int MaxUsers = 50;

    private const string RangeDescription =
        "`from` (inclusive) and `to` (exclusive) are timestamps with an offset; they default to the last 30 days.";

    public static IEndpointRouteBuilder MapMetricsQueryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/metrics/overview", GetOverviewAsync)
            .RequireAuthorization(AdminAuthenticationDefaults.Policy)
            .WithTags("Metrics")
            .WithSummary("Totals, error rate and latency of a project")
            .WithDescription(
                "Trace count, failed traces, error rate (0 to 1), tokens, cost, generation count, and average / p95 trace " +
                "latency in milliseconds (null when no trace has a duration). Traces are counted by start time. " + RangeDescription)
            .Produces<MetricsOverview>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        app.MapGet("/api/v1/metrics/timeseries", GetTimeseriesAsync)
            .RequireAuthorization(AdminAuthenticationDefaults.Policy)
            .WithTags("Metrics")
            .WithSummary("Daily generation usage, grouped by model")
            .WithDescription(
                "One row per UTC day and model that has generations (days without data are not returned). `model` is " +
                "null for generations that did not report one. " + RangeDescription)
            .Produces<IReadOnlyList<TimeseriesPoint>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        app.MapGet("/api/v1/metrics/models", GetModelsAsync)
            .RequireAuthorization(AdminAuthenticationDefaults.Policy)
            .WithTags("Metrics")
            .WithSummary("Per-model breakdown of generations")
            .WithDescription(
                "Calls, failed calls, tokens, cost and average / p95 call latency per model, most expensive first. " +
                RangeDescription)
            .Produces<IReadOnlyList<ModelUsage>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        app.MapGet("/api/v1/metrics/users", GetUsersAsync)
            .RequireAuthorization(AdminAuthenticationDefaults.Policy)
            .WithTags("Metrics")
            .WithSummary("Usage per user")
            .WithDescription(
                $"Traces, failed traces, tokens and cost per `userId` of the trace, most expensive first (at most {MaxUsers}). " +
                "`userId` is null for traces that did not set one. " + RangeDescription)
            .Produces<IReadOnlyList<UserUsage>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        app.MapGet("/api/v1/metrics/top-traces", GetTopTracesAsync)
            .RequireAuthorization(AdminAuthenticationDefaults.Policy)
            .WithTags("Metrics")
            .WithSummary("The most expensive traces")
            .WithDescription(
                $"Traces with a cost, most expensive first (ties: newest first). `limit` is 1 to {MaxTopTraces}, default 10. " +
                "Same item shape as the trace list. " + RangeDescription)
            .Produces<IReadOnlyList<TraceListItem>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static async Task<IResult> GetUsersAsync(
        AppDbContext db, TimeProvider time, Guid? projectId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        if (!TryResolveRange(time, projectId, from, to, out var range, out var error))
        {
            return error;
        }

        var (project, start, end) = range;

        var rows = await db.Database.SqlQuery<UserRow>(
            $"""
            SELECT user_id,
                   COUNT(*)::bigint AS trace_count,
                   COUNT(*) FILTER (WHERE has_error)::bigint AS error_count,
                   COALESCE(SUM(total_input_tokens), 0)::bigint AS input_tokens,
                   COALESCE(SUM(total_output_tokens), 0)::bigint AS output_tokens,
                   COALESCE(SUM(total_cost), 0) AS cost,
                   MAX(start_time) AS last_seen
            FROM traces
            WHERE project_id = {project} AND start_time >= {start} AND start_time < {end}
            GROUP BY user_id
            ORDER BY cost DESC, trace_count DESC, user_id
            LIMIT {MaxUsers}
            """).ToListAsync(ct);

        return Results.Ok(rows.Select(r => new UserUsage(
            r.UserId, r.TraceCount, r.ErrorCount, r.InputTokens, r.OutputTokens, r.Cost, r.LastSeen)).ToList());
    }

    private static async Task<IResult> GetTopTracesAsync(
        AppDbContext db, TimeProvider time, Guid? projectId, DateTimeOffset? from, DateTimeOffset? to, int? limit, CancellationToken ct)
    {
        if (!TryResolveRange(time, projectId, from, to, out var range, out var error))
        {
            return error;
        }

        var take = limit ?? DefaultTopTraces;
        if (take is < 1 or > MaxTopTraces)
        {
            return Bad($"'limit' must be between 1 and {MaxTopTraces}.");
        }

        var (project, start, end) = range;

        var rows = await db.Traces.AsNoTracking()
            .Where(t => t.ProjectId == project && t.StartTime >= start && t.StartTime < end && t.TotalCost > 0)
            .OrderByDescending(t => t.TotalCost)
            .ThenByDescending(t => t.StartTime)
            .ThenByDescending(t => t.Id)
            .Take(take)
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

        return Results.Ok(rows);
    }

    private static async Task<IResult> GetOverviewAsync(
        AppDbContext db, TimeProvider time, Guid? projectId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        if (!TryResolveRange(time, projectId, from, to, out var range, out var error))
        {
            return error;
        }

        var (project, start, end) = range;

        var traces = await db.Database.SqlQuery<TraceTotalsRow>(
            $"""
            SELECT COUNT(*)::bigint AS trace_count,
                   COUNT(*) FILTER (WHERE has_error)::bigint AS error_count,
                   COALESCE(SUM(total_input_tokens), 0)::bigint AS input_tokens,
                   COALESCE(SUM(total_output_tokens), 0)::bigint AS output_tokens,
                   COALESCE(SUM(total_cost), 0) AS cost,
                   AVG(duration_ms)::double precision AS avg_latency_ms,
                   percentile_cont(0.95) WITHIN GROUP (ORDER BY duration_ms) AS latency_percentile_ms
            FROM traces
            WHERE project_id = {project} AND start_time >= {start} AND start_time < {end}
            """).SingleAsync(ct);

        var generations = await db.Database.SqlQuery<long>(
            $"""
            SELECT COUNT(*)::bigint AS "Value"
            FROM observations
            WHERE project_id = {project} AND type = 'Generation' AND start_time >= {start} AND start_time < {end}
            """).SingleAsync(ct);

        return Results.Ok(new MetricsOverview(
            traces.TraceCount,
            traces.ErrorCount,
            traces.TraceCount == 0 ? 0 : (double)traces.ErrorCount / traces.TraceCount,
            generations,
            traces.InputTokens,
            traces.OutputTokens,
            traces.Cost,
            traces.AvgLatencyMs,
            traces.LatencyPercentileMs));
    }

    private static async Task<IResult> GetTimeseriesAsync(
        AppDbContext db, TimeProvider time, Guid? projectId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        if (!TryResolveRange(time, projectId, from, to, out var range, out var error))
        {
            return error;
        }

        var (project, start, end) = range;

        var rows = await db.Database.SqlQuery<TimeseriesRow>(
            $"""
            SELECT (start_time AT TIME ZONE 'UTC')::date AS day,
                   model,
                   COUNT(*)::bigint AS calls,
                   COUNT(*) FILTER (WHERE status = 'Error')::bigint AS error_calls,
                   COALESCE(SUM(input_tokens), 0)::bigint AS input_tokens,
                   COALESCE(SUM(output_tokens), 0)::bigint AS output_tokens,
                   COALESCE(SUM(cost), 0) AS cost
            FROM observations
            WHERE project_id = {project} AND type = 'Generation' AND start_time >= {start} AND start_time < {end}
            GROUP BY 1, model
            ORDER BY 1, model
            """).ToListAsync(ct);

        return Results.Ok(rows.Select(r => new TimeseriesPoint(
            r.Day, r.Model, r.Calls, r.ErrorCalls, r.InputTokens, r.OutputTokens, r.Cost)).ToList());
    }

    private static async Task<IResult> GetModelsAsync(
        AppDbContext db, TimeProvider time, Guid? projectId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        if (!TryResolveRange(time, projectId, from, to, out var range, out var error))
        {
            return error;
        }

        var (project, start, end) = range;

        var rows = await db.Database.SqlQuery<ModelRow>(
            $"""
            SELECT model,
                   COUNT(*)::bigint AS calls,
                   COUNT(*) FILTER (WHERE status = 'Error')::bigint AS error_calls,
                   COALESCE(SUM(input_tokens), 0)::bigint AS input_tokens,
                   COALESCE(SUM(output_tokens), 0)::bigint AS output_tokens,
                   COALESCE(SUM(cost), 0) AS cost,
                   AVG(duration_ms)::double precision AS avg_latency_ms,
                   percentile_cont(0.95) WITHIN GROUP (ORDER BY duration_ms) AS latency_percentile_ms
            FROM observations
            WHERE project_id = {project} AND type = 'Generation' AND start_time >= {start} AND start_time < {end}
            GROUP BY model
            ORDER BY cost DESC, calls DESC, model
            """).ToListAsync(ct);

        return Results.Ok(rows.Select(r => new ModelUsage(
            r.Model, r.Calls, r.ErrorCalls, r.InputTokens, r.OutputTokens, r.Cost, r.AvgLatencyMs, r.LatencyPercentileMs)).ToList());
    }

    private static bool TryResolveRange(
        TimeProvider time,
        Guid? projectId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        out (Guid ProjectId, DateTime From, DateTime To) range,
        out IResult error)
    {
        range = default;
        if (projectId is null)
        {
            error = Bad("'projectId' is required.");
            return false;
        }

        var end = to ?? time.GetUtcNow();
        var start = from ?? end - DefaultRange;
        if (start >= end)
        {
            error = Bad("'from' must be earlier than 'to'.");
            return false;
        }

        range = (projectId.Value, start.UtcDateTime, end.UtcDateTime);
        error = Results.Empty;
        return true;
    }

    private static IResult Bad(string detail) =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: detail);

    // ---- Row types the SQL maps onto (snake_case column = property name; digits do not split, so no "p95" in names;
    // LatencyPercentileMs is the 95th percentile) ----

    private sealed class TraceTotalsRow
    {
        public long TraceCount { get; init; }

        public long ErrorCount { get; init; }

        public long InputTokens { get; init; }

        public long OutputTokens { get; init; }

        public decimal Cost { get; init; }

        public double? AvgLatencyMs { get; init; }

        public double? LatencyPercentileMs { get; init; }
    }

    private sealed class TimeseriesRow
    {
        public DateOnly Day { get; init; }

        public string? Model { get; init; }

        public long Calls { get; init; }

        public long ErrorCalls { get; init; }

        public long InputTokens { get; init; }

        public long OutputTokens { get; init; }

        public decimal Cost { get; init; }
    }

    private sealed class UserRow
    {
        public string? UserId { get; init; }

        public long TraceCount { get; init; }

        public long ErrorCount { get; init; }

        public long InputTokens { get; init; }

        public long OutputTokens { get; init; }

        public decimal Cost { get; init; }

        public DateTime LastSeen { get; init; }
    }

    private sealed class ModelRow
    {
        public string? Model { get; init; }

        public long Calls { get; init; }

        public long ErrorCalls { get; init; }

        public long InputTokens { get; init; }

        public long OutputTokens { get; init; }

        public decimal Cost { get; init; }

        public double? AvgLatencyMs { get; init; }

        public double? LatencyPercentileMs { get; init; }
    }
}

// ---- Response types -----------------------------------------------------------------------------------

internal sealed record MetricsOverview(
    long TraceCount,
    long ErrorTraceCount,
    double ErrorRate,
    long GenerationCount,
    long InputTokens,
    long OutputTokens,
    decimal Cost,
    double? AvgLatencyMs,
    double? P95LatencyMs);

internal sealed record TimeseriesPoint(
    DateOnly Day,
    string? Model,
    long Calls,
    long ErrorCalls,
    long InputTokens,
    long OutputTokens,
    decimal Cost);

internal sealed record ModelUsage(
    string? Model,
    long Calls,
    long ErrorCalls,
    long InputTokens,
    long OutputTokens,
    decimal Cost,
    double? AvgLatencyMs,
    double? P95LatencyMs);

internal sealed record UserUsage(
    string? UserId,
    long TraceCount,
    long ErrorTraceCount,
    long InputTokens,
    long OutputTokens,
    decimal Cost,
    DateTime LastSeen);
