/** An API answer that was not a success. `retryAfterSeconds` is set for 429 when the server sent it. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
    readonly retryAfterSeconds?: number,
  ) {
    super(message);
    this.name = "ApiError";
  }
}

export function readRetryAfter(response: Response): number | undefined {
  const seconds = Number(response.headers.get("Retry-After"));
  return Number.isFinite(seconds) && seconds > 0 ? seconds : undefined;
}

/**
 * fetch for the dashboard's own API calls (same origin, the session cookie goes along). A 401 means the session
 * is missing or expired: go to the login page. Do not use it for the login call itself (a 401 is an answer there).
 */
export async function apiFetch(path: string, init?: RequestInit): Promise<Response> {
  const response = await fetch(path, { credentials: "same-origin", ...init });

  if (response.status === 401) {
    // A full page load on purpose: it also drops everything the expired session left in memory.
    // eslint-disable-next-line @next/next/no-location-assign-relative-destination -- there is no router outside components
    window.location.href = "/login";
    throw new ApiError(401, "Your session has ended. Please sign in again.");
  }

  if (!response.ok) {
    throw new ApiError(
      response.status,
      `The server answered HTTP ${response.status}.`,
      readRetryAfter(response),
    );
  }

  return response;
}
