import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ApiKeysPanel } from "@/components/settings/api-keys-panel";
import type { ApiKeyItem } from "@/lib/api-keys";
import { renderWithQuery } from "@/test-utils";

const fetchMock = vi.fn();

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

const active: ApiKeyItem = {
  id: "k1",
  name: "production backend",
  keyPrefix: "llmobs_AbCdEf12",
  createdAt: "2026-12-01T10:00:00Z",
  lastUsedAt: "2026-12-02T10:00:00Z",
  revokedAt: null,
};
const revoked: ApiKeyItem = {
  ...active,
  id: "k2",
  name: "old key",
  revokedAt: "2026-12-03T10:00:00Z",
};

/** A tiny in-memory server for one project's keys. */
function serve(initial: ApiKeyItem[]) {
  let keys = [...initial];
  fetchMock.mockImplementation((input: RequestInfo | URL, init?: RequestInit) => {
    const method = init?.method ?? "GET";
    if (method === "POST") {
      const name = (JSON.parse(String(init!.body)) as { name: string }).name;
      const created = {
        id: "k9",
        name,
        keyPrefix: "llmobs_ZzZzZz99",
        createdAt: "2026-12-29T10:00:00Z",
      };
      keys = [{ ...created, lastUsedAt: null, revokedAt: null }, ...keys];
      return Promise.resolve(json({ ...created, key: "llmobs_ZzZzZz99-the-full-secret" }, 201));
    }
    if (method === "DELETE") {
      const id = String(input).split("/").pop();
      keys = keys.map((k) => (k.id === id ? { ...k, revokedAt: "2026-12-29T11:00:00Z" } : k));
      return Promise.resolve(new Response(null, { status: 204 }));
    }
    return Promise.resolve(json(keys));
  });
}

beforeEach(() => {
  vi.stubGlobal("fetch", fetchMock);
  Object.assign(navigator, { clipboard: { writeText: vi.fn().mockResolvedValue(undefined) } });
});

afterEach(() => {
  vi.unstubAllGlobals();
  fetchMock.mockReset();
});

describe("ApiKeysPanel", () => {
  it("lists the keys with their prefix and status, never a full key", async () => {
    serve([active, revoked]);
    renderWithQuery(<ApiKeysPanel projectId="p1" />);

    const row = (await screen.findByText("production backend")).closest("tr")!;
    expect(within(row).getByText("llmobs_AbCdEf12…")).toBeInTheDocument();
    expect(within(row).getByText("Active")).toBeInTheDocument();
    const oldRow = screen.getByText("old key").closest("tr")!;
    expect(within(oldRow).getByText("Revoked")).toBeInTheDocument();
    expect(within(oldRow).queryByRole("button", { name: /Revoke/ })).not.toBeInTheDocument();
  });

  it("shows the empty state when the project has no keys", async () => {
    serve([]);
    renderWithQuery(<ApiKeysPanel projectId="p1" />);

    expect(await screen.findByText(/no API keys yet/)).toBeInTheDocument();
  });

  it("creates a key, shows the full secret once, and can dismiss it", async () => {
    serve([]);
    renderWithQuery(<ApiKeysPanel projectId="p1" />);
    await screen.findByText(/no API keys yet/);

    await userEvent.type(screen.getByLabelText("Key name"), "  ci pipeline ");
    await userEvent.click(screen.getByRole("button", { name: "Create key" }));

    const panel = await screen.findByRole("status", { name: "New API key" });
    expect(within(panel).getByText("llmobs_ZzZzZz99-the-full-secret")).toBeInTheDocument();
    const post = fetchMock.mock.calls.find(
      (c) => (c[1] as RequestInit | undefined)?.method === "POST",
    )!;
    expect(String(post[0])).toBe("/api/v1/projects/p1/api-keys");
    expect(JSON.parse(String((post[1] as RequestInit).body))).toEqual({ name: "ci pipeline" });
    expect(await screen.findByText("ci pipeline")).toBeInTheDocument(); // the list refreshed

    await userEvent.click(screen.getByRole("button", { name: "I have saved the key" }));
    expect(screen.queryByText("llmobs_ZzZzZz99-the-full-secret")).not.toBeInTheDocument();
  });

  it("keeps the create button off while the name is blank", async () => {
    serve([]);
    renderWithQuery(<ApiKeysPanel projectId="p1" />);
    await screen.findByText(/no API keys yet/);

    const button = screen.getByRole("button", { name: "Create key" });
    expect(button).toBeDisabled();
    await userEvent.type(screen.getByLabelText("Key name"), "   ");
    expect(button).toBeDisabled();
  });

  it("revokes only after a second confirmation, then shows the key as revoked", async () => {
    serve([active]);
    renderWithQuery(<ApiKeysPanel projectId="p1" />);

    await userEvent.click(await screen.findByRole("button", { name: "Revoke production backend" }));
    expect(
      fetchMock.mock.calls.some((c) => (c[1] as RequestInit | undefined)?.method === "DELETE"),
    ).toBe(false);

    await userEvent.click(screen.getByRole("button", { name: "Confirm revoke" }));

    await waitFor(() => expect(screen.getByText("Revoked")).toBeInTheDocument());
    const del = fetchMock.mock.calls.find(
      (c) => (c[1] as RequestInit | undefined)?.method === "DELETE",
    )!;
    expect(String(del[0])).toBe("/api/v1/projects/p1/api-keys/k1");
  });

  it("can cancel a revoke", async () => {
    serve([active]);
    renderWithQuery(<ApiKeysPanel projectId="p1" />);

    await userEvent.click(await screen.findByRole("button", { name: "Revoke production backend" }));
    await userEvent.click(screen.getByRole("button", { name: "Cancel" }));

    expect(screen.getByRole("button", { name: "Revoke production backend" })).toBeInTheDocument();
    expect(
      fetchMock.mock.calls.some((c) => (c[1] as RequestInit | undefined)?.method === "DELETE"),
    ).toBe(false);
  });

  it("shows an error with a retry when the keys cannot be loaded", async () => {
    fetchMock.mockResolvedValue(new Response("boom", { status: 500 }));
    renderWithQuery(<ApiKeysPanel projectId="p1" />);

    expect(await screen.findByRole("alert")).toHaveTextContent("Could not load the keys");
    expect(screen.getByRole("button", { name: "Retry" })).toBeInTheDocument();
  });

  it("shows an error when creating fails", async () => {
    fetchMock.mockImplementation((_input: RequestInfo | URL, init?: RequestInit) =>
      Promise.resolve(init?.method === "POST" ? new Response("no", { status: 400 }) : json([])),
    );
    renderWithQuery(<ApiKeysPanel projectId="p1" />);
    await screen.findByText(/no API keys yet/);

    await userEvent.type(screen.getByLabelText("Key name"), "x");
    await userEvent.click(screen.getByRole("button", { name: "Create key" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Could not create the key");
  });
});
