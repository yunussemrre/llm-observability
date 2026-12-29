const EMPTY = "–";

export function formatDuration(ms: number | null): string {
  if (ms === null) return EMPTY;
  if (ms < 1000) return `${ms} ms`;
  if (ms < 60_000) return `${(ms / 1000).toFixed(2)} s`;
  return `${Math.floor(ms / 60_000)} min ${Math.round((ms % 60_000) / 1000)} s`;
}

export function formatTokens(input: number, output: number): string {
  if (input === 0 && output === 0) return EMPTY;
  return `${input.toLocaleString("en-US")} → ${output.toLocaleString("en-US")}`;
}

/** USD. A zero cost shows as a dash: it usually means "no price known for the model", not "free". */
export function formatCost(cost: number): string {
  if (cost === 0) return EMPTY;
  return `$${cost.toFixed(cost < 0.01 ? 6 : 4)}`;
}

export function formatDateTime(iso: string): string {
  return new Date(iso).toLocaleString(undefined, { dateStyle: "medium", timeStyle: "medium" });
}

export function formatPercent(ratio: number): string {
  const percent = ratio * 100;
  const text = ratio > 0 && ratio < 0.1 ? percent.toFixed(1) : percent.toFixed(0);
  return `${text.replace(/\.0$/, "")}%`;
}

/** Latency from an average or percentile: fractional milliseconds are rounded. */
export function formatLatency(ms: number | null): string {
  return formatDuration(ms === null ? null : Math.round(ms));
}

export function formatCount(value: number): string {
  return value.toLocaleString("en-US");
}
