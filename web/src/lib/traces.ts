import { apiFetch } from "@/lib/api";

export type Project = { id: string; name: string; createdAt: string };

export type TraceListItem = {
  id: string;
  name: string | null;
  startTime: string;
  endTime: string | null;
  durationMs: number | null;
  userId: string | null;
  sessionId: string | null;
  tags: string[];
  totalInputTokens: number;
  totalOutputTokens: number;
  totalCost: number;
  hasError: boolean;
};

export type TraceListResponse = { items: TraceListItem[]; nextCursor: string | null };

export type TraceStatus = "" | "success" | "error";

/** What the filter bar edits. Dates are plain `YYYY-MM-DD` (the user's local day); empty string = not set. */
export type TraceFilters = {
  search: string;
  status: TraceStatus;
  model: string;
  from: string;
  to: string;
};

export const emptyFilters: TraceFilters = { search: "", status: "", model: "", from: "", to: "" };

export function hasActiveFilters(filters: TraceFilters): boolean {
  return Object.values(filters).some((value) => value !== "");
}

/** Start of the local day, `daysLater` days on, as an instant (ISO, UTC). Null for an unusable date text. */
function localDayStartIso(date: string, daysLater = 0): string | null {
  const day = new Date(`${date}T00:00:00`);
  if (Number.isNaN(day.getTime())) {
    return null;
  }
  day.setDate(day.getDate() + daysLater);
  return day.toISOString();
}

/** The query string of `GET /api/v1/traces`. `to` is a whole day in the UI, the API's `to` is exclusive: next midnight. */
export function buildTracesUrl(
  projectId: string,
  filters: TraceFilters,
  cursor: string | null,
): string {
  const params = new URLSearchParams({ projectId });
  const from = filters.from ? localDayStartIso(filters.from) : null;
  const to = filters.to ? localDayStartIso(filters.to, 1) : null;

  if (filters.search.trim()) params.set("search", filters.search.trim());
  if (filters.status) params.set("status", filters.status);
  if (filters.model.trim()) params.set("model", filters.model.trim());
  if (from) params.set("from", from);
  if (to) params.set("to", to);
  if (cursor) params.set("cursor", cursor);

  return `/api/v1/traces?${params.toString()}`;
}

export async function fetchProjects(): Promise<Project[]> {
  return (await apiFetch("/api/v1/projects")).json() as Promise<Project[]>;
}

export async function fetchTraces(
  projectId: string,
  filters: TraceFilters,
  cursor: string | null,
): Promise<TraceListResponse> {
  return (
    await apiFetch(buildTracesUrl(projectId, filters, cursor))
  ).json() as Promise<TraceListResponse>;
}
