import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ApiError, apiFetch } from "@/lib/api";

const fetchMock = vi.fn();
const originalLocation = window.location;

beforeEach(() => {
  vi.stubGlobal("fetch", fetchMock);
  Object.defineProperty(window, "location", { value: { href: "/traces" }, writable: true });
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.clearAllMocks();
  Object.defineProperty(window, "location", { value: originalLocation, writable: true });
});

describe("apiFetch", () => {
  it("returns the response on success", async () => {
    fetchMock.mockResolvedValue(new Response("{}", { status: 200 }));

    const response = await apiFetch("/api/v1/traces");

    expect(response.status).toBe(200);
  });

  it("sends the user to the login page when the session has ended (401)", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 401 }));

    await expect(apiFetch("/api/v1/traces")).rejects.toMatchObject({ status: 401 });

    expect(window.location.href).toBe("/login");
  });

  it("throws an ApiError with the status for other failures and does not redirect", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 500 }));

    const error = await apiFetch("/api/v1/traces").catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(500);
    expect(window.location.href).toBe("/traces");
  });
});
