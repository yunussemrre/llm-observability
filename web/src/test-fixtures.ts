import type { TraceListItem } from "@/lib/traces";

export function makeTrace(overrides: Partial<TraceListItem> = {}): TraceListItem {
  return {
    id: "trace-1",
    name: "support-reply",
    startTime: "2026-12-01T10:00:00Z",
    endTime: "2026-12-01T10:00:02Z",
    durationMs: 2000,
    userId: "alice",
    sessionId: null,
    tags: [],
    totalInputTokens: 36,
    totalOutputTokens: 51,
    totalCost: 0,
    hasError: false,
    ...overrides,
  };
}
