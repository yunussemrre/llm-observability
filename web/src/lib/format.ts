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

/** USD. A zero cost shows as a dash: until model prices exist (roadmap #23) it means "unknown", not "free". */
export function formatCost(cost: number): string {
  if (cost === 0) return EMPTY;
  return `$${cost.toFixed(cost < 0.01 ? 6 : 4)}`;
}

export function formatDateTime(iso: string): string {
  return new Date(iso).toLocaleString(undefined, { dateStyle: "medium", timeStyle: "medium" });
}
