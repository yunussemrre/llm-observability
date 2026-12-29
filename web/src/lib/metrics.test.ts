import { describe, expect, it } from "vitest";
import {
  DEFAULT_RANGE,
  parseRange,
  pivotByDay,
  rangeFrom,
  type TimeseriesPoint,
} from "@/lib/metrics";

function point(overrides: Partial<TimeseriesPoint>): TimeseriesPoint {
  return {
    day: "2026-12-01",
    model: "gpt-4o",
    calls: 1,
    errorCalls: 0,
    inputTokens: 10,
    outputTokens: 5,
    cost: 1,
    ...overrides,
  };
}

describe("parseRange", () => {
  it("keeps a known range and falls back to the default", () => {
    expect(parseRange("7d")).toBe("7d");
    expect(parseRange("1y")).toBe(DEFAULT_RANGE);
    expect(parseRange(null)).toBe(DEFAULT_RANGE);
  });
});

describe("rangeFrom", () => {
  it("goes back the number of days of the range", () => {
    const now = new Date("2026-12-30T12:00:00Z");

    expect(rangeFrom("7d", now).toISOString()).toBe("2026-12-23T12:00:00.000Z");
  });
});

describe("pivotByDay", () => {
  const from = new Date("2026-12-01T08:00:00Z");
  const to = new Date("2026-12-04T08:00:00Z");

  it("makes one row per UTC day of the range, filling days without data with zeros", () => {
    const { rows } = pivotByDay([point({ day: "2026-12-02" })], "cost", from, to);

    expect(rows.map((r) => r.day)).toEqual([
      "2026-12-01",
      "2026-12-02",
      "2026-12-03",
      "2026-12-04",
    ]);
    expect(rows[0]).toEqual({ day: "2026-12-01", "gpt-4o": 0 });
    expect(rows[1]).toEqual({ day: "2026-12-02", "gpt-4o": 1 });
  });

  it("orders the models by their total, biggest first, and names a missing model", () => {
    const { models } = pivotByDay(
      [
        point({ model: "small", cost: 0.1 }),
        point({ model: null, cost: 0.5 }),
        point({ model: "big", cost: 3 }),
        point({ model: "big", day: "2026-12-02", cost: 1 }),
      ],
      "cost",
      from,
      to,
    );

    expect(models).toEqual(["big", "(unknown model)", "small"]);
  });

  it("can chart calls instead of cost", () => {
    const { rows } = pivotByDay([point({ calls: 7, cost: 0 })], "calls", from, to);

    expect(rows[0]!["gpt-4o"]).toBe(7);
  });
});
