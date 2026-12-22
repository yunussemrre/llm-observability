import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { SignOutButton } from "@/components/sign-out-button";
import { renderWithQuery } from "@/test-utils";

const router = vi.hoisted(() => ({ replace: vi.fn(), refresh: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => router }));

const fetchMock = vi.fn();

beforeEach(() => {
  vi.stubGlobal("fetch", fetchMock);
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("SignOutButton", () => {
  it("signs out, clears the cached data and goes to the login page", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 204 }));
    const { queryClient } = renderWithQuery(<SignOutButton />);
    queryClient.setQueryData(["traces"], [{ id: "1" }]);

    await userEvent.click(screen.getByRole("button", { name: "Sign out" }));

    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/login"));
    expect(fetchMock.mock.calls[0]?.[0]).toBe("/api/v1/auth/logout");
    expect(queryClient.getQueryData(["traces"])).toBeUndefined();
  });
});
