# 0005. Dashboard auth: single admin from environment, cookie session

- Status: Accepted
- Date: 2026-12-09

## Context
Project API keys authenticate the **ingestion** API only. The **Query API** (`/api/v1/traces`, `/api/v1/metrics`, …) and the dashboard expose prompts and responses, which can be sensitive. They need protection too, even for self-hosted installs. Multi-user accounts and roles are explicitly out of MVP scope.

## Decision
- One admin account configured through environment variables (`ADMIN_USERNAME`, `ADMIN_PASSWORD`).
- The **server** owns authentication. ASP.NET Core **cookie authentication** with `POST /api/v1/auth/login`, `POST /api/v1/auth/logout`, `GET /api/v1/auth/me`. The cookie is `HttpOnly`, `SameSite=Lax`, and `Secure` when served over HTTPS.
- Query and management endpoints require the admin cookie. `/api/v1/ingest` requires an API key instead (two separate authentication schemes).
- The Next.js app **proxies `/api/*` to the server on the same origin**, so the browser only talks to one origin: no CORS setup and no tokens in JavaScript.
- Login attempts are rate-limited, and the password is compared in constant time.

Alternatives:
- *No auth (localhost only):* simplest, but one exposed port leaks all prompt data.
- *Static admin token pasted into the UI:* no login screen, but the token ends up in browser storage and is easy to leak.
- *OIDC / full identity:* the right choice for teams, but heavy for the MVP. Possible later.

## Implementation notes (roadmap #9)
- Config section `Admin` (`Admin:Username`, `Admin:Password`; env vars `Admin__Username` / `Admin__Password`, user-secrets in development). The self-host compose file maps `ADMIN_USERNAME` / `ADMIN_PASSWORD` from `deploy/.env` onto them. The server **refuses to start** when either is missing, and logs a warning while the example password `change-me` is in use.
- Credentials are compared as SHA-256 hashes with `CryptographicOperations.FixedTimeEquals`, username and password both always checked. Wrong username and wrong password get the same 401.
- Cookie `llmobs_session`: `HttpOnly`, `SameSite=Lax`, `Secure` on HTTPS (`SameAsRequest`), persistent, 7 days sliding. Unauthenticated API calls get 401/403, never a redirect. `SameSite=Lax` is the CSRF protection, so no antiforgery tokens.
- Login is limited to 5 attempts per client IP per minute (built-in ASP.NET Core rate limiter, fixed window), then 429 with `Retry-After`.
- Endpoints for the dashboard use the `Admin` policy (cookie scheme only); SDK endpoints use the `ApiKey` policy. Neither credential opens the other's endpoints.

## Consequences
- Safe default for self-hosting with minimal setup: two env vars.
- No user management, password reset or roles. Changing the password means changing the env var and restarting.
- The dashboard must be served through the Next.js proxy (or the same origin) for the cookie to work.
- Behind the proxy every login comes from the proxy's IP, so the rate limit is effectively global until forwarded headers are configured. Acceptable for a single admin.
- The cookie is encrypted with ASP.NET Core Data Protection keys. They are stored in PostgreSQL, so a restart or a new container does not sign the admin out (ADR 0011).
