import { describe, expect, it } from "vitest";
import {
  asChatMessages,
  computeTimelines,
  defaultObservationId,
  flattenTree,
  textOfContent,
} from "@/lib/trace-detail";
import { makeObservation, makeTraceDetail } from "@/test-fixtures";

const grandchild = makeObservation({ id: "c", name: "grandchild" });
const child = makeObservation({ id: "b", name: "child", children: [grandchild] });
const sibling = makeObservation({ id: "d", name: "sibling" });
const root = makeObservation({ id: "a", name: "root", type: "span", children: [child, sibling] });

describe("flattenTree", () => {
  it("lists parents before their children, with the depth of each", () => {
    const rows = flattenTree([root]);

    expect(rows.map((r) => [r.node.id, r.depth])).toEqual([
      ["a", 0],
      ["b", 1],
      ["c", 2],
      ["d", 1],
    ]);
  });
});

describe("computeTimelines", () => {
  const trace = makeTraceDetail({
    startTime: "2026-12-01T10:00:00Z",
    endTime: "2026-12-01T10:00:10Z",
  });

  it("places each bar on the trace's time axis", () => {
    const early = makeObservation({
      id: "e",
      startTime: "2026-12-01T10:00:00Z",
      endTime: "2026-12-01T10:00:02Z",
    });
    const late = makeObservation({
      id: "l",
      startTime: "2026-12-01T10:00:05Z",
      endTime: "2026-12-01T10:00:10Z",
    });

    const timelines = computeTimelines(trace, flattenTree([early, late]));

    expect(timelines.get("e")).toEqual({ offsetPercent: 0, widthPercent: 20 });
    expect(timelines.get("l")).toEqual({ offsetPercent: 50, widthPercent: 50 });
  });

  it("gives an event without duration a thin but visible bar", () => {
    const event = makeObservation({
      id: "ev",
      type: "event",
      startTime: "2026-12-01T10:00:05Z",
      endTime: null,
      durationMs: null,
    });

    const bar = computeTimelines(trace, flattenTree([event])).get("ev")!;

    expect(bar.offsetPercent).toBe(50);
    expect(bar.widthPercent).toBeGreaterThan(0);
  });

  it("uses the duration when the end time is missing", () => {
    const open = makeObservation({
      id: "o",
      startTime: "2026-12-01T10:00:00Z",
      endTime: null,
      durationMs: 5000,
    });

    expect(computeTimelines(trace, flattenTree([open])).get("o")?.widthPercent).toBe(50);
  });

  it("stretches the axis when an observation ends after the trace and never leaves 0-100 percent", () => {
    const long = makeObservation({
      id: "x",
      startTime: "2026-12-01T10:00:00Z",
      endTime: "2026-12-01T10:00:20Z",
    });

    const bar = computeTimelines(trace, flattenTree([long])).get("x")!;

    expect(bar.widthPercent).toBe(100);
    expect(bar.offsetPercent + bar.widthPercent).toBeLessThanOrEqual(100);
  });

  it("copes with a trace that has no duration at all", () => {
    const flat = makeTraceDetail({ endTime: null, durationMs: null });
    const point = makeObservation({
      id: "p",
      startTime: flat.startTime,
      endTime: null,
      durationMs: null,
    });

    const bar = computeTimelines(flat, flattenTree([point])).get("p")!;

    expect(Number.isFinite(bar.offsetPercent) && Number.isFinite(bar.widthPercent)).toBe(true);
  });
});

describe("defaultObservationId", () => {
  it("prefers the first failed observation, then the first LLM call, then the first row", () => {
    const failed = makeObservation({ id: "f", type: "span", status: "error" });
    const generation = makeObservation({ id: "g" });
    const span = makeObservation({ id: "s", type: "span" });

    expect(defaultObservationId(flattenTree([span, generation, failed]))).toBe("f");
    expect(defaultObservationId(flattenTree([span, generation]))).toBe("g");
    expect(defaultObservationId(flattenTree([span]))).toBe("s");
    expect(defaultObservationId([])).toBeNull();
  });
});

describe("asChatMessages", () => {
  it("recognizes the SDK's message format", () => {
    const value = [{ role: "user", contents: [{ text: "hi" }] }];

    expect(asChatMessages(value)).toEqual(value);
  });

  it.each([
    null,
    "text",
    [],
    [1],
    [{ role: "user" }],
    [{ role: 1, contents: [] }],
    { role: "user", contents: [] },
  ])("returns null for %j", (value) => {
    expect(asChatMessages(value)).toBeNull();
  });
});

describe("textOfContent", () => {
  it("returns the text of a text part and null for other parts", () => {
    expect(textOfContent({ text: "hello" })).toBe("hello");
    expect(textOfContent({ name: "get_weather", arguments: {} })).toBeNull();
    expect(textOfContent("plain")).toBeNull();
  });
});
