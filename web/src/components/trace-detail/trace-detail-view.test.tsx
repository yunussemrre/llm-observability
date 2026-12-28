import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { TraceDetailView } from "@/components/trace-detail/trace-detail-view";
import { makeObservation, makeTraceDetail } from "@/test-fixtures";
import { renderWithQuery } from "@/test-utils";

const nav = vi.hoisted(() => ({ replace: vi.fn(), search: "project=p1" }));
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: nav.replace }),
  usePathname: () => "/traces/trace-1",
  useSearchParams: () => new URLSearchParams(nav.search),
}));

const fetchMock = vi.fn();

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

const failedStep = makeObservation({
  id: "c",
  name: "write answer",
  status: "error",
  errorMessage: "model not found",
  parentObservationId: "a",
});
const retrieval = makeObservation({
  id: "b",
  name: "retrieve",
  type: "span",
  parentObservationId: "a",
});
const pipeline = makeObservation({
  id: "a",
  name: "rag-pipeline",
  type: "span",
  children: [retrieval, failedStep],
});
const trace = makeTraceDetail({ hasError: true, observations: [pipeline] });

beforeEach(() => {
  nav.search = "project=p1";
  vi.stubGlobal("fetch", fetchMock);
});

afterEach(() => {
  vi.unstubAllGlobals();
  fetchMock.mockReset(); // also drops queued one-time answers a test did not use
  vi.clearAllMocks();
});

describe("TraceDetailView", () => {
  it("shows a loading state, then the trace with its nested observations", async () => {
    fetchMock.mockResolvedValue(json(trace));
    renderWithQuery(<TraceDetailView id="trace-1" />);

    expect(screen.getByRole("status", { name: "Loading trace" })).toBeInTheDocument();

    expect(await screen.findByRole("heading", { name: "support-reply" })).toBeInTheDocument();
    expect(String(fetchMock.mock.calls[0]?.[0])).toBe("/api/v1/traces/trace-1?projectId=p1");
    const depths = screen
      .getAllByRole("button", { name: /rag-pipeline|retrieve|write answer/ })
      .map((b) => b.getAttribute("data-depth"));
    expect(depths).toEqual(["0", "1", "1"]);
  });

  it("opens the failed observation first, so the error is the first thing seen", async () => {
    fetchMock.mockResolvedValue(json(trace));
    renderWithQuery(<TraceDetailView id="trace-1" />);

    expect(await screen.findByRole("alert")).toHaveTextContent("model not found");
    expect(screen.getByRole("heading", { name: "write answer" })).toBeInTheDocument();
  });

  it("selects an observation in the URL when it is clicked", async () => {
    fetchMock.mockResolvedValue(json(trace));
    renderWithQuery(<TraceDetailView id="trace-1" />);

    await userEvent.click(await screen.findByRole("button", { name: /retrieve/ }));

    expect(nav.replace).toHaveBeenCalledWith("/traces/trace-1?project=p1&obs=b", { scroll: false });
  });

  it("shows the observation named in the URL", async () => {
    nav.search = "project=p1&obs=b";
    fetchMock.mockResolvedValue(json(trace));
    renderWithQuery(<TraceDetailView id="trace-1" />);

    expect(await screen.findByRole("heading", { name: "retrieve" })).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("falls back to the default when the URL names an unknown observation", async () => {
    nav.search = "project=p1&obs=nope";
    fetchMock.mockResolvedValue(json(trace));
    renderWithQuery(<TraceDetailView id="trace-1" />);

    expect(await screen.findByRole("heading", { name: "write answer" })).toBeInTheDocument();
  });

  it("says so for an unknown trace (404) and links back to the list", async () => {
    fetchMock.mockResolvedValue(json({}, 404));
    renderWithQuery(<TraceDetailView id="missing" />);

    expect(await screen.findByRole("heading", { name: "Trace not found" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Back to the trace list" })).toHaveAttribute(
      "href",
      "/traces?project=p1",
    );
    expect(fetchMock).toHaveBeenCalledTimes(1); // a 404 is not retried
  });

  it("shows an error with a retry button for other failures", async () => {
    fetchMock
      .mockResolvedValueOnce(json({}, 500))
      .mockResolvedValueOnce(json({}, 500))
      .mockResolvedValueOnce(json(trace));
    renderWithQuery(<TraceDetailView id="trace-1" />);

    expect(await screen.findByRole("alert")).toHaveTextContent("Could not load the trace");
    await userEvent.click(screen.getByRole("button", { name: "Retry" }));

    await waitFor(() =>
      expect(screen.getByRole("heading", { name: "support-reply" })).toBeInTheDocument(),
    );
  });

  it("explains a missing project parameter without calling the API", () => {
    nav.search = "";
    renderWithQuery(<TraceDetailView id="trace-1" />);

    expect(screen.getByRole("heading", { name: "Project missing" })).toBeInTheDocument();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("handles a trace without observations", async () => {
    fetchMock.mockResolvedValue(json(makeTraceDetail()));
    renderWithQuery(<TraceDetailView id="trace-1" />);

    expect(await screen.findByText("This trace has no observations (yet).")).toBeInTheDocument();
  });
});
