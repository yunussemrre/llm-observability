import { describe, expect, it } from "vitest";
import { formatCost, formatDuration, formatTokens } from "@/lib/format";

describe("formatDuration", () => {
  it.each([
    [null, "–"],
    [250, "250 ms"],
    [1500, "1.50 s"],
    [75_000, "1 min 15 s"],
  ])("%s -> %s", (ms, expected) => {
    expect(formatDuration(ms)).toBe(expected);
  });
});

describe("formatTokens", () => {
  it("shows input and output, or a dash when both are zero", () => {
    expect(formatTokens(1234, 56)).toBe("1,234 → 56");
    expect(formatTokens(0, 0)).toBe("–");
  });
});

describe("formatCost", () => {
  it("shows a dash for zero (unknown until prices exist) and keeps small amounts visible", () => {
    expect(formatCost(0)).toBe("–");
    expect(formatCost(0.000123)).toBe("$0.000123");
    expect(formatCost(1.5)).toBe("$1.5000");
  });
});
