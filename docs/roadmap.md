# Roadmap: Phase 1 (MVP, v0.1.0)

Each item becomes one GitHub issue and ideally one PR. Format: **title**, then description, then **AC** (acceptance criteria).
Source: [PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §10–11. Decisions: [decisions/](decisions/).

## H0: Foundations
- [x] **#0 `chore: scaffold monorepo, solution, compose and initial ADRs`**: folder layout, `.slnx`, build props, CPM, editorconfig, Postgres compose, CLAUDE.md, ADRs 0001–0007, minimal CI.
  AC: `dotnet build` has 0 warnings, `dotnet test` is green, Postgres is healthy via compose.

## H1: Server
- [x] **#1 `feat(server): EF Core data model and initial migration`**: Project, ApiKey, Trace, Observation, ModelPrice + indexes (`Trace(ProjectId, StartTime DESC)`, `Observation(TraceId)`, `Observation(ProjectId, Model, StartTime)`).
  AC: migration applies on a Testcontainers Postgres, and the indexes exist.
- [x] **#2 `feat(server): apply migrations on startup`**: dev/self-host only, behind a config switch.
  AC: tables are created on a clean DB at startup. The switch can turn it off.
- [x] **#3 `feat(server): API key generation and hashing`**: key = recognizable prefix + random secret. Only the SHA-256 hash and `KeyPrefix` are stored. See ADR 0009.
  AC: the plain key is never persisted, and a revoked key is not found by the lookup (the HTTP 401 is tested in #4).
- [x] **#4 `feat(server): x-api-key authentication handler`**: resolves the project from the key, updates `LastUsedAt` (throttled, at most once per minute per key). Adds `GET /api/v1/auth/api-key` so SDKs/users can check a key.
  AC: missing, bad or revoked key → 401, valid key → project id available to the endpoint.
- [x] **#5 `feat(server): POST /api/v1/ingest contract and validation`**: request/response DTOs, per-item validation (each item parsed on its own), partial success, limits 500 items / 5 MB → 413. Also the bounded `IngestionQueue` (writer side): full queue → 503 + `Retry-After`.
  AC: 202 + `{ accepted, rejected[] }`, with tests for every error case.
- [x] **#6 `feat(server): Channel-based ingestion worker`**: `BackgroundService` that reads `IngestionQueue`, writes in batches with idempotent upsert (`ON CONFLICT`), creates stub traces (ADR 0008). See ADR 0003.
  AC: sending the same batch twice creates no duplicates. Observation before its trace works. Shutdown drains the queue.
- [x] **#7 `feat(server): trace aggregates`**: TotalInputTokens/TotalOutputTokens/TotalCost/HasError are recomputed from the stored observations after every write (DurationMs comes from the trace item). See ADR 0010.
  AC: totals are correct even when observations arrive before or after their trace.
- [x] **#8 `docs(server): OpenAPI + Scalar for the ingestion contract`**: `/openapi/v1.json` and `/scalar`, `x-api-key` security scheme, batch items as a `type`-discriminated union.
  AC: `/scalar` shows the ingest endpoint with request/response schemas.
- [x] **#9 `feat(server): admin cookie authentication`**: env admin, `POST /api/v1/auth/login|logout`, `GET /api/v1/auth/me`, login rate limit, `Admin` policy for dashboard endpoints. See ADR 0005.
  AC: query endpoints without a cookie → 401. Wrong password → 401. Login attempts are rate-limited.

## H2: SDK
- [x] **#10 `feat(sdk): options and DI registration (AddLlmObservability)`**: code and configuration-section overloads, all options validated at startup (missing/invalid endpoint or key, batch limits).
  AC: missing endpoint or API key → clear validation error at startup.
- [x] **#11 `feat(sdk): ObservabilityChatClient for GetResponseAsync`**: latency, usage, model, provider, errors, `CaptureContent` switch. Writes to a bounded drop-oldest `TelemetryQueue`; each call gets its own trace until #13.
  AC: the user's exceptions are rethrown unchanged. SDK-internal errors are logged and swallowed.
- [x] **#12 `feat(sdk): streaming support`**: updates pass through immediately. The call is recorded once when the stream ends: completed, failed or cancelled (error, partial output kept), or stopped early by the app (success, partial output). Usage and model come from the combined updates.
  AC: tested with a fake streaming client. Early cancellation still records an observation.
- [x] **#13 `feat(sdk): ILlmTracer and AsyncLocal trace context`**: `tracer.StartTrace(name, userId, sessionId, tags, metadata)` groups calls; the trace is sent once on dispose. An automatic trace is created when none is open. See ADR 0006.
  AC: calls inside a scope share one trace. Concurrent requests don't mix traces.
- [x] **#14 `feat(sdk): batching background exporter`**: `TelemetryExporter` (hosted service) sends 100 items / 2 s (configurable) through a named `HttpClient`, flushes on shutdown (5 s limit), splits batches on 413, logs failures and rejected items (throttled). End-to-end test: real SDK → real server → database.
  AC: tests with a fake HTTP handler for batching, flush and overflow.
- [x] **#15 `feat(sdk): retry with exponential backoff`**: own retry loop in `TelemetrySender` (no Polly). Retries network errors, timeouts, 5xx, 408 and 429; no retry on 400/401/403/other 4xx. 3 retries, waits 1 s → 2 s → 4 s (+ 0–20 % jitter, max 30 s); `Retry-After` wins (also capped at 30 s). Sends stay sequential, so batch order is kept. Shutdown only cancels the waits between retries (that batch is dropped and logged); the 5 s shutdown flush bounds its own retries.
  AC: the app keeps working when the server is down (test). No exceptions reach the caller.
- [x] **#16 `feat(samples): console sample with a real LLM call`**: provider settings from user-secrets. One code path for OpenAI and Ollama (OpenAI-compatible API): `OpenAI:Endpoint` empty = OpenAI, `http://localhost:11434/v1` = Ollama (no key needed). One trace with a plain and a streaming call. The first project + key come from a dev-only bootstrap (ADR 0010). Verified live with Ollama (llama3.2): trace and both observations in the DB, token usage present for the streaming call too.
  AC: running the sample creates a trace in the DB within 5 seconds.

## H3: Query API + Web
- [x] **#17 `feat(server): GET /api/v1/traces with filters and cursor pagination`**: admin cookie, `projectId` required. Filters: from (inclusive) / to (exclusive), model (exact, any observation), status (`success|error` = `HasError`), search (ILIKE on name, user id, session id), limit (default 50, max 200). Keyset cursor on `(StartTime DESC, Id DESC)`, so new rows do not shift pages. Bad parameters → 400.
  AC: a test for each filter. The cursor stays stable when new rows arrive.
- [x] **#18 `feat(server): GET /api/v1/traces/{id} with observation tree`**: admin cookie, `projectId` required (other project or unknown id → 404). The tree is built on the server; siblings ordered by start time; an observation with an unknown parent (ADR 0008) or in a parent loop becomes a root, none is lost. Input/output/parameters/metadata are returned as JSON, `type`/`status` as lowercase strings.
  AC: the parent/child tree is correct, and unknown ids → 404.
- [x] **#19 `chore(web): scaffold Next.js + Tailwind + shadcn/ui + TanStack Query`**: strict TS (6.0.3: newest in the `<6.1` peer range of typescript-eslint / eslint-config-next), ESLint 9, Prettier, Vitest, dark/light theme (next-themes), `/api` rewrite to the server (`API_BASE_URL`), `engines.node` pinned. Versions and the reasons: `web/README.md`.
  AC: lint + typecheck + build pass. CI web job added.
- [x] **#20 `feat(web): login page and session handling`**: `/login` form (401 / 429 with `Retry-After` / unreachable messages). Pages under `src/app/(app)` are guarded in a server layout that asks the server (`GET /auth/me` with the browser cookie, `API_BASE_URL`), so there is no flash and no cookie-name coupling. `apiFetch` sends the user to `/login` on 401 (expired session). Sign out clears the query cache.
  AC: a logged-out user is redirected to login. Logout works.
- [x] **#21 `feat(web): traces list page`**: `/traces` (`/` redirects). Filters (search, status, model, from/to day) and the project live in the URL. "Load more" with the API cursor (`useInfiniteQuery`). Skeleton, error + retry, and two empty states ("No traces yet" with the SDK snippet, "No traces match" with a clear button). Needed `GET /api/v1/projects` (admin, read-only part of #26, pulled forward).: table, filters, cursor pagination, loading and empty states (an empty state shows how to connect the SDK).
  AC: Vitest component test for the table and the empty state.
- [x] **#22 `feat(web): trace detail page`**: waterfall/tree on the left, observation panel on the right (input, output, params, tokens, cost, error), collapsible JSON, copy button. Done: hand-written JSON viewer, chat message view with a Raw JSON toggle, selected step kept in the URL (`?obs=`). Demo batch for dashboard work: `samples/demo-data/`.
  AC: renders nested observations and error observations correctly.

## H4: Cost + Overview
- [x] **#23 `feat(server): ModelPrice seed and cost calculation`**: pattern match (most specific wins), `ValidFrom`, client-sent cost as an override. Done: `Pricing/CostCalculator`, seeded prices for 46 OpenAI and Claude models (checked against the official pages on 2026-12-30), cost filled in `IngestionWriter`, optional `cost` on the wire, price columns renamed to `..._per_1m`.
  AC: unit tests for matching, date validity and the override.
- [x] **#24 `feat(server): metrics overview, timeseries and models endpoints`**: totals, error rate, avg/p95 latency (`percentile_cont`), daily series grouped by model. Done: `GET /api/v1/metrics/overview|timeseries|models` (`projectId` required, `from`/`to` default to the last 30 days, UTC days, generations only for the model views).
  AC: tests against known seeded data.
- [x] **#25 `feat(web): overview page with KPI cards and charts`**: Recharts, per-model breakdown, top 10 most expensive traces. Done: stacked bars per day and model, KPI cards, models table, `GET /api/v1/metrics/top-traces`; project and range (7/30/90 days) are in the URL.
  AC: date range changes refetch the data. Loading and empty states are designed.
- [x] **#26 `feat(web): settings page with API key management`**: project info, create a key (shown once), revoke a key. Includes the server project/key endpoints. Done: `GET/POST /api/v1/projects/{id}/api-keys`, `DELETE .../{keyId}`; revoke asks twice; the empty traces page links to Settings.
  AC: a new key works for ingestion right away, and a revoked key gets 401.

## H5: Release
- [x] **#27 `chore(deploy): Dockerfiles for server and web + full compose`**: multi-stage Alpine images, non-root, health checks; web starts after a healthy server. Data Protection keys live in PostgreSQL (ADR 0011), a clean install gets a "Default" project (ADR 0010 update). PostgreSQL is published on 127.0.0.1 only.
  AC: on a clean machine `docker compose up` → dashboard at http://localhost:3000. Migrations run automatically.
- [x] **#28 `ci: full pipeline (dotnet + web)`**: three jobs, including one that builds the Docker images and signs in through the compose stack. All three are required on `main`; the repository admin can still push directly.
  AC: required checks on PRs (build, test, lint, typecheck).
- [ ] **#29 `ci(sdk): NuGet publish on tag`**: `.github/workflows/release.yml` tests, packs and publishes on a `v*` tag; a manual run is a rehearsal without publishing. Open: final package name, nuget.org account, repo secret `NUGET_API_KEY`.
  AC: pushing a `v*` tag publishes the package + symbols. The API key is stored in repo secrets.
- [ ] **#30 `docs: README quickstart, architecture diagram, demo GIF`**: written (`docs/images/demo.gif`). Open: one person follows the quickstart from zero. The first image build alone took 7 minutes on a slow connection.
  AC: a new user goes from zero to seeing a trace in 5 minutes by following the README.
- [ ] **#31 `chore: v0.1.0 release`**
  AC: every item of the brief's Definition of Done is checked. GitHub release + NuGet 0.1.0.

## Later (noted, out of current scope)
- Exact costs: record cached input tokens in the SDK and support price tiers for long prompts (GPT above 272K input tokens, Claude Haiku 5.5 above 100K). Today cached calls are overestimated and very long ones underestimated.
- Edit model prices in the dashboard (Phase 2 of the brief). Until then new models need a seed migration.
- Models endpoint (distinct models of a project) so the trace list can offer a model dropdown instead of a free-text exact match.
- Move the web app to TypeScript 7 and ESLint 10 once `typescript-eslint`, `eslint-config-next` and its plugins (`eslint-plugin-react`, `eslint-plugin-import`) list them in `peerDependencies`.
- Trace search inside observation input/output (needs a jsonb/full-text index; today `search` covers name, user id and session id only).
- Activity/OpenTelemetry bridge for the SDK (with OTLP ingestion, Phase 3).
- Data retention / cleanup of old traces.
- Multi-targeting the SDK to older .NET versions, if users ask (ADR 0007).
- SDK spans inside a trace (`tracer.StartSpan(...)`, `ParentObservationId`) for nested steps such as retrieval or tool calls.
- Time to first token for streaming calls (needs a new observation field on the server and in the dashboard).
- `NuGet.config` with package source mapping (supply-chain hardening).
- Cache API key lookups in memory (short TTL) if the per-request DB lookup ever shows up in profiles. Trade-off: a revoked key keeps working until the cache entry expires.
- Return RFC 7807 ProblemDetails bodies for 401/4xx responses (consider together with ingestion errors in #5).
- `/health` should also check the database (e.g. ASP.NET Core health checks with a DbContext check). Today it returns "ok" even when Postgres is down.
- Create and rename projects in the dashboard (today only the "Default" project from the first start exists).
- Resolve the `/api` proxy target of the web image at runtime instead of build time, needed if prebuilt images are published.
- Forwarded headers (`X-Forwarded-For`) behind the Next.js proxy / a reverse proxy, so the login rate limit is per real client IP. Only trust known proxies.
- Config switch to turn off `/openapi` and `/scalar` (they are on in every environment today), if self-hosters ask for it.
- Faster ingestion writes: today each item is one `INSERT ... ON CONFLICT` inside one transaction per group. If profiles show it, batch them (`NpgsqlBatch`, or `COPY` into a temp table + one upsert).
