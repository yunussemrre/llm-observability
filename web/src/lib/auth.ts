import { ApiError, apiFetch, readRetryAfter } from "@/lib/api";

const LOGIN_URL = "/api/v1/auth/login";
const LOGOUT_URL = "/api/v1/auth/logout";

/** Signs in. Resolves on success, throws <see cref="ApiError"/> with a message the form can show. */
export async function login(username: string, password: string): Promise<void> {
  let response: Response;
  try {
    response = await fetch(LOGIN_URL, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ username, password }),
    });
  } catch {
    throw new ApiError(0, "The server could not be reached. Is it running?");
  }

  if (response.ok) {
    return;
  }

  if (response.status === 401) {
    throw new ApiError(401, "Invalid username or password.");
  }

  if (response.status === 429) {
    const seconds = readRetryAfter(response);
    throw new ApiError(
      429,
      seconds
        ? `Too many attempts. Try again in ${seconds} seconds.`
        : "Too many attempts. Try again in a minute.",
      seconds,
    );
  }

  throw new ApiError(response.status, `Sign-in failed (HTTP ${response.status}).`);
}

export async function logout(): Promise<void> {
  await apiFetch(LOGOUT_URL, { method: "POST" });
}
