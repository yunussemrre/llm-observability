import { apiFetch } from "@/lib/api";

export type ObservationType = "generation" | "span" | "event";

export type ObservationNode = {
  id: string;
  parentObservationId: string | null;
  type: ObservationType;
  name: string | null;
  startTime: string;
  endTime: string | null;
  durationMs: number | null;
  provider: string | null;
  model: string | null;
  input: unknown;
  output: unknown;
  modelParameters: unknown;
  inputTokens: number | null;
  outputTokens: number | null;
  totalTokens: number | null;
  cost: number | null;
  costCurrency: string;
  status: "success" | "error";
  errorMessage: string | null;
  metadata: unknown;
  children: ObservationNode[];
};

export type TraceDetail = {
  id: string;
  name: string | null;
  startTime: string;
  endTime: string | null;
  durationMs: number | null;
  userId: string | null;
  sessionId: string | null;
  tags: string[];
  metadata: unknown;
  totalInputTokens: number;
  totalOutputTokens: number;
  totalCost: number;
  hasError: boolean;
  observations: ObservationNode[];
};

export async function fetchTraceDetail(projectId: string, id: string): Promise<TraceDetail> {
  const url = `/api/v1/traces/${encodeURIComponent(id)}?projectId=${encodeURIComponent(projectId)}`;
  return (await apiFetch(url)).json() as Promise<TraceDetail>;
}

// ---- tree and waterfall -------------------------------------------------------------------------------------

export type TreeRow = { node: ObservationNode; depth: number };

/** The observation tree as a flat list in display order (parent first, then its children), with each depth. */
export function flattenTree(nodes: ObservationNode[], depth = 0): TreeRow[] {
  return nodes.flatMap((node) => [{ node, depth }, ...flattenTree(node.children, depth + 1)]);
}

export type Timeline = { offsetPercent: number; widthPercent: number };

/** A bar never gets thinner than this, so an event or a very short call can still be seen and clicked. */
const MIN_BAR_PERCENT = 0.8;

function endMs(node: ObservationNode): number {
  const start = Date.parse(node.startTime);
  if (node.endTime) return Date.parse(node.endTime);
  return node.durationMs !== null ? start + node.durationMs : start;
}

/** Where each observation's bar sits on the trace's time axis (0 to 100 percent), by observation id. */
export function computeTimelines(trace: TraceDetail, rows: TreeRow[]): Map<string, Timeline> {
  const traceStart = Date.parse(trace.startTime);
  const traceEnd = Math.max(
    trace.endTime ? Date.parse(trace.endTime) : traceStart,
    ...rows.map((row) => endMs(row.node)),
  );
  const total = Math.max(traceEnd - traceStart, 1);

  const timelines = new Map<string, Timeline>();
  for (const { node } of rows) {
    const offset = Math.min(
      Math.max(((Date.parse(node.startTime) - traceStart) / total) * 100, 0),
      100 - MIN_BAR_PERCENT,
    );
    const width = Math.max(
      ((endMs(node) - Date.parse(node.startTime)) / total) * 100,
      MIN_BAR_PERCENT,
    );
    timelines.set(node.id, { offsetPercent: offset, widthPercent: Math.min(width, 100 - offset) });
  }
  return timelines;
}

/** What to show first: the first failed observation, else the first LLM call, else the first row. */
export function defaultObservationId(rows: TreeRow[]): string | null {
  const pick =
    rows.find((row) => row.node.status === "error") ??
    rows.find((row) => row.node.type === "generation") ??
    rows[0];
  return pick?.node.id ?? null;
}

// ---- chat messages ------------------------------------------------------------------------------------------

export type ChatMessage = { role: string; contents: unknown[] };

/** The SDK stores prompts and answers as `[{ role, contents: [{ text }] }]`. Null for anything else. */
export function asChatMessages(value: unknown): ChatMessage[] | null {
  if (!Array.isArray(value) || value.length === 0) return null;

  const messages: ChatMessage[] = [];
  for (const item of value) {
    if (typeof item !== "object" || item === null) return null;
    const { role, contents } = item as { role?: unknown; contents?: unknown };
    if (typeof role !== "string" || !Array.isArray(contents)) return null;
    messages.push({ role, contents });
  }
  return messages;
}

/** The text of one content part, or null when it is not plain text (a tool call, an image...). */
export function textOfContent(content: unknown): string | null {
  if (typeof content === "object" && content !== null && "text" in content) {
    const { text } = content as { text: unknown };
    return typeof text === "string" ? text : null;
  }
  return null;
}
