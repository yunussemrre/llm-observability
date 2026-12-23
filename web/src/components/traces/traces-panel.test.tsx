import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { TracesPanel } from "@/components/traces/traces-panel";
import { emptyFilters } from "@/lib/traces";
import { makeTrace } from "@/test-fixtures";
import { renderWithQuery } from "@/test-utils";

const fetchMock = vi.fn();

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

beforeEach(() => {
  vi.stubGlobal("fetch", fetchMock);
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

function renderPanel(filters = emptyFilters, onClearFilters = vi.fn()) {
  renderWithQuery(<TracesPanel projectId="p1" filters={filters} onClearFilters={onClearFilters} />);
  return onClearFilters;
}

describe("TracesPanel", () => {
  it("shows a loading state first, then the traces", async () => {
    fetchMock.mockResolvedValue(json({ items: [makeTrace()], nextCursor: null }));
    renderPanel();

    expect(screen.getByRole("status", { name: "Loading traces" })).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: "support-reply" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Load more" })).not.toBeInTheDocument();
  });

  it("explains how to connect the SDK when the project has no traces at all", async () => {
    fetchMock.mockResolvedValue(json({ items: [], nextCursor: null }));
    renderPanel();

    expect(await screen.findByRole("heading", { name: "No traces yet" })).toBeInTheDocument();
    expect(screen.getByText(/UseLlmObservability/)).toBeInTheDocument();
  });

  it("says that nothing matches when filters are set, and lets the user clear them", async () => {
    fetchMock.mockResolvedValue(json({ items: [], nextCursor: null }));
    const onClear = renderPanel({ ...emptyFilters, status: "error" });

    expect(await screen.findByRole("heading", { name: "No traces match" })).toBeInTheDocument();
    expect(screen.queryByText(/UseLlmObservability/)).not.toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: "Clear filters" }));
    expect(onClear).toHaveBeenCalled();
  });

  it("loads the next page with the cursor and appends it", async () => {
    fetchMock
      .mockResolvedValueOnce(
        json({ items: [makeTrace({ id: "a", name: "first" })], nextCursor: "CURSOR1" }),
      )
      .mockResolvedValueOnce(
        json({ items: [makeTrace({ id: "b", name: "second" })], nextCursor: null }),
      );
    renderPanel();

    await userEvent.click(await screen.findByRole("button", { name: "Load more" }));

    expect(await screen.findByRole("link", { name: "second" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "first" })).toBeInTheDocument();
    expect(String(fetchMock.mock.calls[1]?.[0])).toContain("cursor=CURSOR1");
    expect(screen.queryByRole("button", { name: "Load more" })).not.toBeInTheDocument();
  });

  it("sends the filters to the API", async () => {
    fetchMock.mockResolvedValue(json({ items: [makeTrace()], nextCursor: null }));
    renderPanel({ ...emptyFilters, status: "error", model: "llama3.2" });

    await screen.findByRole("link", { name: "support-reply" });

    const url = String(fetchMock.mock.calls[0]?.[0]);
    expect(url).toContain("projectId=p1");
    expect(url).toContain("status=error");
    expect(url).toContain("model=llama3.2");
  });

  it("shows an error with a retry button", async () => {
    fetchMock
      .mockResolvedValueOnce(json({}, 500))
      .mockResolvedValueOnce(json({ items: [makeTrace()], nextCursor: null }));
    renderPanel();

    expect(await screen.findByRole("alert")).toHaveTextContent("Could not load the traces");
    await userEvent.click(screen.getByRole("button", { name: "Retry" }));

    await waitFor(() =>
      expect(screen.getByRole("link", { name: "support-reply" })).toBeInTheDocument(),
    );
  });
});
