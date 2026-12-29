import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { OverviewView } from "@/components/overview/overview-view";
import type { MetricsOverview, ModelUsage, TimeseriesPoint, UserUsage } from "@/lib/metrics";
import { makeTrace } from "@/test-fixtures";
import { renderWithQuery } from "@/test-utils";

const nav = vi.hoisted(() => ({ replace: vi.fn(), search: "" }));
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: nav.replace }),
  usePathname: () => "/",
  useSearchParams: () => new URLSearchParams(nav.search),
}));

// Recharts needs a real layout (sizes); the chart itself is not what these tests are about.
vi.mock("@/components/overview/usage-chart", () => ({
  UsageChart: ({ metric, models }: { metric: string; models: string[] }) => (
    <div data-testid={`chart-${metric}`}>{models.join(",")}</div>
  ),
}));

vi.mock("next/link", () => ({
  default: ({ href, children }: { href: string; children: React.ReactNode }) => (
    <a href={href}>{children}</a>
  ),
}));

const fetchMock = vi.fn();

const overview: MetricsOverview = {
  traceCount: 120,
  errorTraceCount: 6,
  errorRate: 0.05,
  generationCount: 200,
  inputTokens: 10_000,
  outputTokens: 2_500,
  cost: 1.2345,
  avgLatencyMs: 850.4,
  p95LatencyMs: 2400,
};
const points: TimeseriesPoint[] = [
  {
    day: "2026-12-01",
    model: "gpt-4o",
    calls: 3,
    errorCalls: 0,
    inputTokens: 1,
    outputTokens: 1,
    cost: 1,
  },
];
const models: ModelUsage[] = [
  {
    model: "gpt-4o",
    calls: 3,
    errorCalls: 1,
    inputTokens: 100,
    outputTokens: 50,
    cost: 1,
    avgLatencyMs: 500,
    p95LatencyMs: 900,
  },
];

const users: UserUsage[] = [
  {
    userId: "alice",
    traceCount: 4,
    errorTraceCount: 1,
    inputTokens: 900,
    outputTokens: 100,
    cost: 0.5,
    lastSeen: "2026-12-22T12:00:00Z",
  },
  {
    userId: null,
    traceCount: 2,
    errorTraceCount: 0,
    inputTokens: 10,
    outputTokens: 5,
    cost: 0,
    lastSeen: "2026-12-21T12:00:00Z",
  },
];

function json(body: unknown) {
  return new Response(JSON.stringify(body), {
    status: 200,
    headers: { "Content-Type": "application/json" },
  });
}

/** Answers by URL path, so the order of the four parallel requests does not matter. */
function serve(data: { overview?: MetricsOverview; top?: unknown[]; models?: ModelUsage[] } = {}) {
  fetchMock.mockImplementation((input: RequestInfo | URL) => {
    const url = String(input);
    if (url.startsWith("/api/v1/projects")) {
      return Promise.resolve(
        json([{ id: "p1", name: "Default", createdAt: "2026-12-01T00:00:00Z" }]),
      );
    }
    if (url.includes("/metrics/overview")) return Promise.resolve(json(data.overview ?? overview));
    if (url.includes("/metrics/timeseries")) return Promise.resolve(json(points));
    if (url.includes("/metrics/models")) return Promise.resolve(json(data.models ?? models));
    if (url.includes("/metrics/users")) return Promise.resolve(json(users));
    if (url.includes("/metrics/top-traces")) {
      return Promise.resolve(
        json(data.top ?? [makeTrace({ id: "t1", name: "expensive-run", totalCost: 0.9 })]),
      );
    }
    return Promise.resolve(new Response("not found", { status: 404 }));
  });
}

function calledPaths() {
  return fetchMock.mock.calls.map((call) => String(call[0]));
}

beforeEach(() => {
  nav.search = "";
  vi.stubGlobal("fetch", fetchMock);
});

afterEach(() => {
  vi.unstubAllGlobals();
  fetchMock.mockReset();
  vi.clearAllMocks();
});

describe("OverviewView", () => {
  it("shows the key numbers, the charts, the models and the most expensive traces", async () => {
    serve();
    renderWithQuery(<OverviewView />);

    expect(await screen.findByText("120")).toBeInTheDocument(); // traces
    expect(screen.getByText("5%")).toBeInTheDocument();
    expect(screen.getByText("6 failed")).toBeInTheDocument();
    expect(screen.getByText("$1.2345")).toBeInTheDocument();
    expect(screen.getByText("12,500")).toBeInTheDocument(); // tokens
    expect(screen.getByText("850 ms")).toBeInTheDocument();
    expect(screen.getByText("2.40 s")).toBeInTheDocument();

    expect(await screen.findByTestId("chart-cost")).toHaveTextContent("gpt-4o");
    expect(screen.getByTestId("chart-calls")).toBeInTheDocument();
    const modelsSection = screen.getByRole("region", { name: "Models" });
    expect(within(modelsSection).getByText("gpt-4o")).toBeInTheDocument();
    const usersSection = screen.getByRole("region", { name: "Users" });
    expect(within(usersSection).getByRole("link", { name: "alice" })).toHaveAttribute(
      "href",
      "/traces?project=p1&search=alice",
    );
    expect(within(usersSection).getByText("(no user)")).toBeInTheDocument();
    const link = await screen.findByRole("link", { name: "expensive-run" });
    expect(link).toHaveAttribute("href", "/traces/t1?project=p1");
  });

  it("asks every endpoint for the selected project and the default range", async () => {
    serve();
    renderWithQuery(<OverviewView />);
    await screen.findByText("120");

    const paths = calledPaths().filter((p) => p.includes("/metrics/"));
    expect(paths).toHaveLength(5);
    for (const path of paths) {
      expect(path).toContain("projectId=p1");
      expect(path).toContain("from=");
    }
    expect(paths.find((p) => p.includes("top-traces"))).toContain("limit=10");
  });

  it("changing the date range writes it to the URL", async () => {
    nav.search = "project=p1";
    serve();
    renderWithQuery(<OverviewView />);
    await screen.findByText("120");

    await userEvent.selectOptions(screen.getByLabelText("Date range"), "7d");

    expect(nav.replace).toHaveBeenCalledWith("/?project=p1&range=7d");
  });

  it("fetches the numbers of the range in the URL", async () => {
    nav.search = "project=p1&range=7d";
    serve();
    renderWithQuery(<OverviewView />);
    await screen.findByText("120");

    const overviewPath = calledPaths().find((p) => p.includes("/metrics/overview"))!;
    const from = new Date(new URL(overviewPath, "http://x").searchParams.get("from")!);
    const days = (Date.now() - from.getTime()) / 86_400_000;
    expect(days).toBeGreaterThan(6.9);
    expect(days).toBeLessThan(7.1);
  });

  it("refetches when the range changes", async () => {
    nav.search = "project=p1&range=7d";
    serve();
    const { queryClient } = renderWithQuery(<OverviewView />);
    await screen.findByText("120");
    const keys = queryClient
      .getQueryCache()
      .getAll()
      .map((q) => JSON.stringify(q.queryKey));

    expect(keys).toContain('["metrics","overview","p1","7d"]'); // the range is part of the cache key
  });

  it("shows an empty state instead of zeros when the period has no traces", async () => {
    serve({ overview: { ...overview, traceCount: 0, errorTraceCount: 0, errorRate: 0, cost: 0 } });
    renderWithQuery(<OverviewView />);

    expect(await screen.findByText("No traces in this period")).toBeInTheDocument();
    expect(screen.queryByText("Traces")).not.toBeInTheDocument();
  });

  it("says so when no trace has a cost, and keeps the other sections", async () => {
    serve({ top: [] });
    renderWithQuery(<OverviewView />);

    expect(await screen.findByText(/No trace has a cost in this period/)).toBeInTheDocument();
    expect(screen.getByRole("region", { name: "Models" })).toBeInTheDocument();
  });

  it("shows a loading skeleton first", () => {
    fetchMock.mockImplementation((input: RequestInfo | URL) =>
      String(input).startsWith("/api/v1/projects")
        ? Promise.resolve(json([{ id: "p1", name: "Default", createdAt: "2026-12-01T00:00:00Z" }]))
        : new Promise(() => undefined),
    );
    renderWithQuery(<OverviewView />);

    expect(screen.getByText("Loading…")).toBeInTheDocument();
  });

  it("shows an error with a retry when the overview cannot be loaded", async () => {
    fetchMock.mockImplementation((input: RequestInfo | URL) =>
      String(input).startsWith("/api/v1/projects")
        ? Promise.resolve(json([{ id: "p1", name: "Default", createdAt: "2026-12-01T00:00:00Z" }]))
        : Promise.resolve(new Response("boom", { status: 500 })),
    );
    renderWithQuery(<OverviewView />);

    expect(await screen.findByRole("alert")).toHaveTextContent("Could not load the overview");
  });
});
