import "server-only";
import { cookies } from "next/headers";

// Same default as the /api rewrite in next.config.ts.
const apiBaseUrl = process.env.API_BASE_URL ?? "http://localhost:5080";

export type Session = { username: string };

/**
 * Asks the server who the browser's session cookie belongs to. The server decides: an expired or forged cookie
 * gives null, same as no cookie. Used by server components, so the browser never sees a protected page flash.
 */
export async function getSession(): Promise<Session | null> {
  const cookie = (await cookies()).toString();
  if (!cookie) {
    return null;
  }

  try {
    const response = await fetch(`${apiBaseUrl}/api/v1/auth/me`, {
      headers: { cookie },
      cache: "no-store",
    });
    return response.ok ? ((await response.json()) as Session) : null;
  } catch {
    return null; // server down: treat as signed out, the login page then shows its own error on submit
  }
}
