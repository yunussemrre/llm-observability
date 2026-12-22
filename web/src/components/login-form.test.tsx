import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { LoginForm } from "@/components/login-form";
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

async function submit(username = "admin", password = "secret") {
  await userEvent.type(screen.getByLabelText("Username"), username);
  await userEvent.type(screen.getByLabelText("Password"), password);
  await userEvent.click(screen.getByRole("button", { name: "Sign in" }));
}

describe("LoginForm", () => {
  it("posts the credentials and goes to the start page on success", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 204 }));
    renderWithQuery(<LoginForm />);

    await submit();

    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/"));
    expect(router.refresh).toHaveBeenCalled();
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toBe("/api/v1/auth/login");
    expect(init.method).toBe("POST");
    expect(JSON.parse(init.body as string)).toEqual({ username: "admin", password: "secret" });
  });

  it("shows a message for wrong credentials and stays on the page", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 401 }));
    renderWithQuery(<LoginForm />);

    await submit("admin", "wrong");

    expect(await screen.findByRole("alert")).toHaveTextContent("Invalid username or password.");
    expect(router.replace).not.toHaveBeenCalled();
  });

  it("tells how long to wait when the server rate-limits the login", async () => {
    fetchMock.mockResolvedValue(
      new Response(null, { status: 429, headers: { "Retry-After": "42" } }),
    );
    renderWithQuery(<LoginForm />);

    await submit();

    expect(await screen.findByRole("alert")).toHaveTextContent("Try again in 42 seconds.");
  });

  it("shows a message when the server cannot be reached", async () => {
    fetchMock.mockRejectedValue(new TypeError("fetch failed"));
    renderWithQuery(<LoginForm />);

    await submit();

    expect(await screen.findByRole("alert")).toHaveTextContent("could not be reached");
  });

  it("does not send an empty form", async () => {
    renderWithQuery(<LoginForm />);

    await userEvent.click(screen.getByRole("button", { name: "Sign in" }));

    expect(fetchMock).not.toHaveBeenCalled();
  });
});
