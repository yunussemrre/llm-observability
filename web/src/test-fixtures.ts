import type { ObservationNode, TraceDetail } from "@/lib/trace-detail";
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

export function makeObservation(overrides: Partial<ObservationNode> = {}): ObservationNode {
  return {
    id: "obs-1",
    parentObservationId: null,
    type: "generation",
    name: "chat",
    startTime: "2026-12-01T10:00:00Z",
    endTime: "2026-12-01T10:00:02Z",
    durationMs: 2000,
    provider: "openai",
    model: "llama3.2",
    input: [{ role: "user", contents: [{ text: "Hello?" }] }],
    output: [{ role: "assistant", contents: [{ text: "Hi there." }] }],
    modelParameters: { temperature: 0.2 },
    inputTokens: 36,
    outputTokens: 51,
    totalTokens: 87,
    cost: null,
    costCurrency: "USD",
    status: "success",
    errorMessage: null,
    metadata: null,
    children: [],
    ...overrides,
  };
}

export function makeTraceDetail(overrides: Partial<TraceDetail> = {}): TraceDetail {
  return {
    id: "trace-1",
    name: "support-reply",
    startTime: "2026-12-01T10:00:00Z",
    endTime: "2026-12-01T10:00:10Z",
    durationMs: 10_000,
    userId: "alice",
    sessionId: null,
    tags: ["sample"],
    metadata: null,
    totalInputTokens: 36,
    totalOutputTokens: 51,
    totalCost: 0,
    hasError: false,
    observations: [],
    ...overrides,
  };
}
