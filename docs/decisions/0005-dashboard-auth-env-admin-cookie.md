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

## Consequences
- Safe default for self-hosting with minimal setup: two env vars.
- No user management, password reset or roles. Changing the password means changing the env var and restarting.
- The dashboard must be served through the Next.js proxy (or the same origin) for the cookie to work.
