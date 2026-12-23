import { describe, expect, it } from "vitest";
import { buildTracesUrl, emptyFilters, hasActiveFilters } from "@/lib/traces";

const PROJECT = "11111111-1111-1111-1111-111111111111";

function paramsOf(url: string) {
  return new URL(url, "http://localhost").searchParams;
}

describe("buildTracesUrl", () => {
  it("sends only the project when no filter is set", () => {
    const url = buildTracesUrl(PROJECT, emptyFilters, null);

    expect(url).toBe(`/api/v1/traces?projectId=${PROJECT}`);
  });

  it("sends every set filter and the cursor, trimming the text fields", () => {
    const params = paramsOf(
      buildTracesUrl(
        PROJECT,
        { ...emptyFilters, search: "  alice ", status: "error", model: " llama3.2 " },
        "abc",
      ),
    );

    expect(params.get("search")).toBe("alice");
    expect(params.get("status")).toBe("error");
    expect(params.get("model")).toBe("llama3.2");
    expect(params.get("cursor")).toBe("abc");
  });

  it("turns the chosen days into local midnights, with the end day included (exclusive next midnight)", () => {
    const params = paramsOf(
      buildTracesUrl(PROJECT, { ...emptyFilters, from: "2026-12-01", to: "2026-12-03" }, null),
    );

    expect(params.get("from")).toBe(new Date("2026-12-01T00:00:00").toISOString());
    expect(params.get("to")).toBe(new Date("2026-12-04T00:00:00").toISOString());
  });

  it("ignores a date text that is not a date", () => {
    const params = paramsOf(buildTracesUrl(PROJECT, { ...emptyFilters, from: "nope" }, null));

    expect(params.has("from")).toBe(false);
  });
});

describe("hasActiveFilters", () => {
  it("is false for the empty filters and true as soon as one is set", () => {
    expect(hasActiveFilters(emptyFilters)).toBe(false);
    expect(hasActiveFilters({ ...emptyFilters, model: "x" })).toBe(true);
  });
});
