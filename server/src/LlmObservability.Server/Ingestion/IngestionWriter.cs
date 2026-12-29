using LlmObservability.Server.Data;
using LlmObservability.Server.Domain;
using LlmObservability.Server.Pricing;
using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.Ingestion;

/// <summary>
/// Writes one group of validated items in a single transaction. Idempotent: writing the same items again
/// changes nothing (client-generated ids + upserts, ADR 0004 / ADR 0010). No loop or retry here, that's the
/// worker's job, so this class is easy to test directly.
/// </summary>
internal sealed class IngestionWriter(AppDbContext db, ILogger<IngestionWriter> logger)
{
    public async Task<IngestionWriteResult> WriteAsync(IReadOnlyList<IngestionItem> items, CancellationToken ct)
    {
        var traces = items.OfType<TraceIngestionItem>().Select(i => i.Trace).ToList();
        var observations = items.OfType<ObservationIngestionItem>().Select(i => i.Observation).ToList();
        var skipped = 0;

        // Cost comes from the price table unless the client sent one (#23). One query for the whole group.
        if (observations.Any(o => o.Cost is null && o.Model is not null))
        {
            var prices = await db.ModelPrices.AsNoTracking().ToListAsync(ct);
            foreach (var observation in observations)
            {
                CostCalculator.Apply(observation, prices);
            }
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // 1) Traces first, so observations in the same group find their real trace (not a stub).
        foreach (var trace in traces)
        {
            if (await UpsertTraceAsync(trace, ct) == 0)
            {
                skipped++;
                logger.LogWarning("Skipped trace {TraceId}: the id belongs to another project.", trace.Id);
            }
        }

        // 2) Stub traces for observations that arrived before their trace (ADR 0008).
        foreach (var observation in observations.DistinctBy(o => o.TraceId))
        {
            await InsertStubTraceAsync(observation, ct);
        }

        // 3) Observations, but only into traces of the SAME project (one query for the whole group).
        var traceIds = observations.Select(o => o.TraceId).Distinct().ToList();
        var traceOwners = await db.Traces
            .Where(t => traceIds.Contains(t.Id))
            .Select(t => new { t.Id, t.ProjectId })
            .ToDictionaryAsync(t => t.Id, t => t.ProjectId, ct);

        foreach (var observation in observations)
        {
            if (traceOwners[observation.TraceId] != observation.ProjectId
                || await UpsertObservationAsync(observation, ct) == 0)
            {
                skipped++;
                logger.LogWarning(
                    "Skipped observation {ObservationId}: its trace or id belongs to another project.", observation.Id);
            }
        }

        // 4) Totals of every touched trace, recomputed from its observations (ADR 0010).
        if (traceIds.Count > 0)
        {
            await RecomputeTotalsAsync([.. traceIds], ct);
        }

        await transaction.CommitAsync(ct);
        return new IngestionWriteResult(items.Count - skipped, skipped);
    }

    /// <summary>
    /// Recomputes instead of adding the new values: a re-sent observation would be counted twice by
    /// "total += x", but a SUM over the stored rows is always right, whatever the order or repetition.
    /// </summary>
    private Task<int> RecomputeTotalsAsync(Guid[] traceIds, CancellationToken ct) => db.Database.ExecuteSqlAsync(
        $"""
        UPDATE traces AS t SET
            total_input_tokens = s.input_tokens, total_output_tokens = s.output_tokens,
            total_cost = s.cost, has_error = s.has_error
        FROM (
            SELECT trace_id,
                   COALESCE(SUM(input_tokens), 0) AS input_tokens,
                   COALESCE(SUM(output_tokens), 0) AS output_tokens,
                   COALESCE(SUM(cost), 0) AS cost,
                   BOOL_OR(status = {ObservationStatus.Error.ToString()}) AS has_error
            FROM observations
            WHERE trace_id = ANY({traceIds})
            GROUP BY trace_id
        ) AS s
        WHERE t.id = s.trace_id
        """,
        ct);

    /// <summary>
    /// Insert or update. The WHERE on the conflict branch means: never touch a trace of another project.
    /// Returns 0 rows in that case. Totals are not touched here.
    /// </summary>
    private Task<int> UpsertTraceAsync(Trace t, CancellationToken ct) => db.Database.ExecuteSqlAsync(
        $"""
        INSERT INTO traces (id, project_id, name, start_time, end_time, duration_ms, user_id, session_id, tags, metadata,
                            total_input_tokens, total_output_tokens, total_cost, has_error)
        VALUES ({t.Id}, {t.ProjectId}, {t.Name}, {t.StartTime}, {t.EndTime}, {t.DurationMs}, {t.UserId}, {t.SessionId},
                {t.Tags}, CAST({t.Metadata} AS jsonb), 0, 0, 0, FALSE)
        ON CONFLICT (id) DO UPDATE SET
            name = EXCLUDED.name, start_time = EXCLUDED.start_time, end_time = EXCLUDED.end_time,
            duration_ms = EXCLUDED.duration_ms, user_id = EXCLUDED.user_id, session_id = EXCLUDED.session_id,
            tags = EXCLUDED.tags, metadata = EXCLUDED.metadata
        WHERE traces.project_id = EXCLUDED.project_id
        """,
        ct);

    /// <summary>Creates a placeholder trace if none exists yet; does nothing otherwise.</summary>
    private Task<int> InsertStubTraceAsync(Observation o, CancellationToken ct) => db.Database.ExecuteSqlAsync(
        $"""
        INSERT INTO traces (id, project_id, start_time, tags, total_input_tokens, total_output_tokens, total_cost, has_error)
        VALUES ({o.TraceId}, {o.ProjectId}, {o.StartTime}, {Array.Empty<string>()}, 0, 0, 0, FALSE)
        ON CONFLICT (id) DO NOTHING
        """,
        ct);

    /// <summary>Insert or update; never updates an observation of another project (returns 0 then).</summary>
    private Task<int> UpsertObservationAsync(Observation o, CancellationToken ct) => db.Database.ExecuteSqlAsync(
        $"""
        INSERT INTO observations (id, trace_id, project_id, parent_observation_id, type, name, start_time, end_time,
                                  duration_ms, provider, model, input, output, model_parameters, input_tokens,
                                  output_tokens, total_tokens, cost, cost_currency, status, error_message, metadata)
        VALUES ({o.Id}, {o.TraceId}, {o.ProjectId}, {o.ParentObservationId}, {o.Type.ToString()}, {o.Name}, {o.StartTime},
                {o.EndTime}, {o.DurationMs}, {o.Provider}, {o.Model}, CAST({o.Input} AS jsonb), CAST({o.Output} AS jsonb),
                CAST({o.ModelParameters} AS jsonb), {o.InputTokens}, {o.OutputTokens}, {o.TotalTokens}, {o.Cost},
                {o.CostCurrency}, {o.Status.ToString()}, {o.ErrorMessage}, CAST({o.Metadata} AS jsonb))
        ON CONFLICT (id) DO UPDATE SET
            trace_id = EXCLUDED.trace_id, parent_observation_id = EXCLUDED.parent_observation_id, type = EXCLUDED.type,
            name = EXCLUDED.name, start_time = EXCLUDED.start_time, end_time = EXCLUDED.end_time,
            duration_ms = EXCLUDED.duration_ms, provider = EXCLUDED.provider, model = EXCLUDED.model,
            input = EXCLUDED.input, output = EXCLUDED.output, model_parameters = EXCLUDED.model_parameters,
            input_tokens = EXCLUDED.input_tokens, output_tokens = EXCLUDED.output_tokens,
            total_tokens = EXCLUDED.total_tokens, cost = EXCLUDED.cost, cost_currency = EXCLUDED.cost_currency,
            status = EXCLUDED.status, error_message = EXCLUDED.error_message, metadata = EXCLUDED.metadata
        WHERE observations.project_id = EXCLUDED.project_id
        """,
        ct);
}

/// <param name="Written">Items inserted or updated.</param>
/// <param name="Skipped">Items ignored because their id belongs to another project.</param>
internal sealed record IngestionWriteResult(int Written, int Skipped);
