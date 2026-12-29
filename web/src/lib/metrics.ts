import { apiFetch } from "@/lib/api";
import type { TraceListItem } from "@/lib/traces";

export type MetricsOverview = {
  traceCount: number;
  errorTraceCount: number;
  /** 0 to 1 */
  errorRate: number;
  generationCount: number;
  inputTokens: number;
  outputTokens: number;
  cost: number;
  avgLatencyMs: number | null;
  p95LatencyMs: number | null;
};

export type TimeseriesPoint = {
  /** `YYYY-MM-DD`, a UTC day */
  day: string;
  model: string | null;
  calls: number;
  errorCalls: number;
  inputTokens: number;
  outputTokens: number;
  cost: number;
};

export type ModelUsage = {
  model: string | null;
  calls: number;
  errorCalls: number;
  inputTokens: number;
  outputTokens: number;
  cost: number;
  avgLatencyMs: number | null;
  p95LatencyMs: number | null;
};

export type UserUsage = {
  /** Null for traces that did not set a user id. */
  userId: string | null;
  traceCount: number;
  errorTraceCount: number;
  inputTokens: number;
  outputTokens: number;
  cost: number;
  lastSeen: string;
};

export const NO_USER = "(no user)";

export const RANGES = [
  { id: "7d", days: 7, label: "Last 7 days" },
  { id: "30d", days: 30, label: "Last 30 days" },
  { id: "90d", days: 90, label: "Last 90 days" },
] as const;

export type RangeId = (typeof RANGES)[number]["id"];

export const DEFAULT_RANGE: RangeId = "30d";

export const UNKNOWN_MODEL = "(unknown model)";

export function parseRange(value: string | null): RangeId {
  return RANGES.find((range) => range.id === value)?.id ?? DEFAULT_RANGE;
}

/** Rolling window ending now. The API's `to` defaults to now, so only `from` is sent. */
export function rangeFrom(range: RangeId, now: Date = new Date()): Date {
  const days = RANGES.find((r) => r.id === range)!.days;
  return new Date(now.getTime() - days * 24 * 60 * 60 * 1000);
}

function metricsUrl(
  path: string,
  projectId: string,
  range: RangeId,
  extra?: Record<string, string>,
) {
  const params = new URLSearchParams({
    projectId,
    from: rangeFrom(range).toISOString(),
    ...extra,
  });
  return `/api/v1/metrics/${path}?${params.toString()}`;
}

export async function fetchOverview(projectId: string, range: RangeId): Promise<MetricsOverview> {
  return (
    await apiFetch(metricsUrl("overview", projectId, range))
  ).json() as Promise<MetricsOverview>;
}

export async function fetchTimeseries(
  projectId: string,
  range: RangeId,
): Promise<TimeseriesPoint[]> {
  return (await apiFetch(metricsUrl("timeseries", projectId, range))).json() as Promise<
    TimeseriesPoint[]
  >;
}

export async function fetchModels(projectId: string, range: RangeId): Promise<ModelUsage[]> {
  return (await apiFetch(metricsUrl("models", projectId, range))).json() as Promise<ModelUsage[]>;
}

export async function fetchTopTraces(projectId: string, range: RangeId): Promise<TraceListItem[]> {
  return (
    await apiFetch(metricsUrl("top-traces", projectId, range, { limit: "10" }))
  ).json() as Promise<TraceListItem[]>;
}

export async function fetchUsers(projectId: string, range: RangeId): Promise<UserUsage[]> {
  return (await apiFetch(metricsUrl("users", projectId, range))).json() as Promise<UserUsage[]>;
}

export type DayRow = { day: string } & Record<string, number | string>;

function utcDay(date: Date): string {
  return date.toISOString().slice(0, 10);
}

/**
 * One row per UTC day of the range (days without data are filled with zeros, the API leaves them out) and one
 * numeric column per model, for a stacked chart. `models` is ordered by the total of `metric`, biggest first.
 */
export function pivotByDay(
  points: TimeseriesPoint[],
  metric: "cost" | "calls",
  from: Date,
  to: Date,
): { rows: DayRow[]; models: string[] } {
  const totals = new Map<string, number>();
  const byDay = new Map<string, Map<string, number>>();

  for (const point of points) {
    const model = point.model ?? UNKNOWN_MODEL;
    const value = point[metric];
    totals.set(model, (totals.get(model) ?? 0) + value);
    const row = byDay.get(point.day) ?? new Map<string, number>();
    row.set(model, (row.get(model) ?? 0) + value);
    byDay.set(point.day, row);
  }

  const models = [...totals.keys()].sort(
    (a, b) => totals.get(b)! - totals.get(a)! || a.localeCompare(b),
  );

  const rows: DayRow[] = [];
  const last = utcDay(to);
  for (
    let cursor = new Date(`${utcDay(from)}T00:00:00Z`);
    utcDay(cursor) <= last;
    cursor = new Date(cursor.getTime() + 24 * 60 * 60 * 1000)
  ) {
    const day = utcDay(cursor);
    const values = byDay.get(day);
    const row: DayRow = { day };
    for (const model of models) {
      row[model] = values?.get(model) ?? 0;
    }
    rows.push(row);
  }

  return { rows, models };
}
