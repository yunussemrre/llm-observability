import { screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { SettingsView } from "@/components/settings/settings-view";
import { renderWithQuery } from "@/test-utils";

const nav = vi.hoisted(() => ({ replace: vi.fn(), search: "" }));
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: nav.replace }),
  usePathname: () => "/settings",
  useSearchParams: () => new URLSearchParams(nav.search),
}));

const fetchMock = vi.fn();
const json = (body: unknown) =>
  new Response(JSON.stringify(body), {
    status: 200,
    headers: { "Content-Type": "application/json" },
  });

beforeEach(() => {
  nav.search = "";
  vi.stubGlobal("fetch", fetchMock);
});

afterEach(() => {
  vi.unstubAllGlobals();
  fetchMock.mockReset();
});

describe("SettingsView", () => {
  it("shows the project info and loads its keys", async () => {
    fetchMock.mockImplementation((input: RequestInfo | URL) =>
      Promise.resolve(
        String(input) === "/api/v1/projects"
          ? json([{ id: "p1", name: "Default", createdAt: "2026-12-01T00:00:00Z" }])
          : json([]),
      ),
    );
    renderWithQuery(<SettingsView />);

    const project = await screen.findByRole("region", { name: "Project" });
    expect(project).toHaveTextContent("Default");
    expect(project).toHaveTextContent("p1");
    expect(await screen.findByText(/no API keys yet/)).toBeInTheDocument();
    expect(fetchMock.mock.calls.map((c) => String(c[0]))).toContain("/api/v1/projects/p1/api-keys");
  });

  it("offers a project switch only when there is more than one project", async () => {
    fetchMock.mockImplementation((input: RequestInfo | URL) =>
      Promise.resolve(
        String(input) === "/api/v1/projects"
          ? json([
              { id: "p1", name: "Default", createdAt: "2026-12-01T00:00:00Z" },
              { id: "p2", name: "Other", createdAt: "2026-12-02T00:00:00Z" },
            ])
          : json([]),
      ),
    );
    renderWithQuery(<SettingsView />);

    expect(await screen.findByRole("combobox", { name: "Project" })).toBeInTheDocument();
  });
});
