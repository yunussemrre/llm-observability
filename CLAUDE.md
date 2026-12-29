# CLAUDE.md

Short rules and commands for Claude Code. **Read [PROJECT_BRIEF.md](PROJECT_BRIEF.md) first. It is the single source of truth.**
Roadmap / issue list: [docs/roadmap.md](docs/roadmap.md). Decisions: [docs/decisions/](docs/decisions/).

## Working agreement
- **Language:** talk to the maintainer in **Turkish**. Everything in the repo (code, comments, commits, docs, issues, PRs) is in **English**. Exception: `PROJECT_BRIEF.md` stays in its Turkish original.
- **One session = one task (one roadmap item / GitHub issue).** Loop: plan → wait for approval → implement → `build` + `test` → summarize → suggest a commit message.
- Explain every important technical decision briefly (why + the alternative). Architectural decisions get an ADR in `docs/decisions/NNNN-title.md` (Context / Decision / Consequences; template `0000-template.md`).
- Prefer simple, readable, testable code. No "clever" abstractions unless asked (e.g. no repository-over-EF).
- Out-of-scope findings are **not** implemented. Note them under "Later" in `docs/roadmap.md`.
- Never invent library APIs or package versions. Check NuGet/npm or the official docs, or ask.
- **Out of MVP (don't add unless asked):** multi-user auth/roles, multi-tenancy/SaaS, ClickHouse, Kubernetes/Helm, prompt management, evaluator, alerting, OTLP, SDKs for other languages.

## Commits & PRs
- Conventional Commits: `feat(server): …`, `fix(sdk): …`, `docs: …`, `chore: …`, `test: …`, `ci: …`.
- **No `Co-Authored-By` lines, no "Claude"/"AI generated" wording in commits, and no "Generated with Claude Code" in PR descriptions.**
- Default branch: `main`.

## Secrets
- Never put API keys or connection strings in code. Use `deploy/.env` (git-ignored; template `deploy/.env.example`) or `dotnet user-secrets`.

## Toolchain (pinned)
- .NET SDK 10.0.405 (`global.json`, `rollForward: latestFeature`), target `net10.0`
- Node 24 LTS (`.nvmrc`; `web/package.json` `engines` + `engine-strict`), npm. Web: Next.js 16, React 19, Tailwind 4, TypeScript 6.0 (typescript-eslint and eslint-config-next support `<6.1`), ESLint 9 (see `web/README.md`)
- PostgreSQL 18 (`postgres:18-alpine`)
- Tests: xUnit v3 on Microsoft Testing Platform (`global.json` → `test.runner`)
- NuGet versions: Central Package Management in `Directory.Packages.props` (csproj files have no versions)

## Commands (run from repo root)
```bash
dotnet build LlmObservability.slnx
dotnet test --solution LlmObservability.slnx        # MTP mode: --solution is required

# Local Postgres (development: server and web run outside Docker)
cp deploy/.env.example deploy/.env                  # first time only
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --wait postgres
# Full stack in Docker (postgres + server + web, http://localhost:3000). Stop the local server and web first (same ports, same database volume).
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait
docker compose -f deploy/docker-compose.yml --env-file deploy/.env down

# Web (from web/; open the terminal in C:\... with an UPPERCASE drive letter on Windows, see web/README.md)
npm ci
npm run dev                                         # http://localhost:3000, /api/* is proxied to the server (API_BASE_URL)
npm run lint && npm run format:check && npm run typecheck && npm test && npm run build

# Local tools (dotnet-ef, pinned in dotnet-tools.json)
dotnet tool restore

# Server connection string (dev): stored in user-secrets, never in appsettings/code
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=llm_observability;Username=<user>;Password=<password>" --project server/src/LlmObservability.Server
# Dashboard admin (required: the server refuses to start without it)
dotnet user-secrets set "Admin:Username" "admin" --project server/src/LlmObservability.Server
dotnet user-secrets set "Admin:Password" "<password>" --project server/src/LlmObservability.Server

# EF Core migrations (files live in server/src/LlmObservability.Server/Data/Migrations)
# The server applies pending migrations on startup when Database:MigrateOnStartup=true
# (true in appsettings.Development.json, false by default; env var Database__MigrateOnStartup).
dotnet ef migrations add <Name> --project server/src/LlmObservability.Server --output-dir Data/Migrations
dotnet ef database update --project server/src/LlmObservability.Server

# Server (http://localhost:5080, GET /health; API docs at /scalar, OpenAPI JSON at /openapi/v1.json)
dotnet run --project server/src/LlmObservability.Server

# Sample (one trace with a plain and a streaming call). Settings go to user-secrets, never into code.
S=samples/LlmObservability.Samples.Console
dotnet user-secrets set "LlmObservability:Endpoint" "http://localhost:5080" --project $S
# The dev server (Development env, empty DB) creates a "Default" project and prints its API key ONCE on first start (ADR 0010).
dotnet user-secrets set "LlmObservability:ApiKey" "<key printed by the server>" --project $S
# a) OpenAI: Endpoint stays empty, model defaults to gpt-4o-mini
dotnet user-secrets set "OpenAI:ApiKey" "<openai key>" --project $S
# b) Ollama (OpenAI-compatible API): no key needed, set the endpoint and a pulled model
dotnet user-secrets set "OpenAI:Endpoint" "http://localhost:11434/v1" --project $S
dotnet user-secrets set "OpenAI:Model" "llama3.2" --project $S
dotnet run --project $S

# Demo data: 8 traces (nested steps, tool calls, errors, a local model) for dashboard work and demos.
# One command, any project API key. Idempotent (fixed ids): sending it twice changes nothing.
curl -sS -X POST http://localhost:5080/api/v1/ingest -H "x-api-key: $LLMOBS_API_KEY" -H "Content-Type: application/json" --data-binary @samples/demo-data/demo-traces.json
# Reply: {"accepted":29,"rejected":[]}. The key is the one the dev server printed (see above). To pull it from the sample's secrets:
#   LLMOBS_API_KEY=$(dotnet user-secrets list --project $S | sed -n 's/^LlmObservability:ApiKey = //p')
```

## Layout
- `server/src|tests`: ASP.NET Core API (ingestion + query)
- `sdk/dotnet/src|tests`: `LlmObservability.Sdk` NuGet package
- `samples/`: console app using the SDK
- `web/`: Next.js dashboard (from roadmap #19)
- `evaluator/`: Phase 4, README only
- `deploy/`: docker-compose, `.env.example`. Dockerfiles: `server/Dockerfile` (context: repo root, allow-list `.dockerignore`), `web/Dockerfile` (context: `web/`; `API_BASE_URL` is a build argument because Next.js fixes the `/api` rewrite at build time)
- `docs/`: architecture, ADRs, roadmap

## Code conventions
- `Directory.Build.props`: nullable, implicit usings, warnings as errors, latest analyzers, code style enforced in build.
- The product name lives in `Directory.Build.props` (`ProductSlug`, `ProductDisplayName`) and in the runtime constants `LlmObservabilityConstants` (SDK) / `ServerConstants` (server). Use them, don't hard-code the name.
- Test names: `Method_or_behavior_expected_result` (underscores allowed in tests).
- Data access: EF Core directly via `AppDbContext` (no repository layer). Entities in `Domain/`, mappings in `Data/Configurations/` (one `IEntityTypeConfiguration` per entity). DB naming is snake_case. DbContext options come only from `UseAppDatabase(...)`.
- After changing an entity, always add a migration. The test `Model_has_no_changes_missing_from_migrations` fails otherwise.
- SDK-facing endpoints: `.RequireAuthorization(ApiKeyAuthenticationDefaults.Policy)` and read the project with `User.GetProjectId()` (`Auth/`). Never log API keys.
- Dashboard endpoints (query, settings): `.RequireAuthorization(AdminAuthenticationDefaults.Policy)` (admin session cookie). Tests log in with `ServerFactory.AdminUsername` / `AdminPassword`; the client keeps the cookie.
- Ingestion (`Ingestion/`): `IngestionValidator` (pure, per item) → `IngestionQueue` (bounded channel) → `IngestionWorker` → `IngestionWriter`. `ProjectId` always comes from the API key, never from the request body. Limits live in `IngestionLimits`. Writes are idempotent upserts that never touch rows of another project (`ON CONFLICT ... WHERE project_id = EXCLUDED.project_id`).
- Every endpoint gets OpenAPI metadata (`WithTags`, `WithSummary`, `Produces*`). Endpoints that parse the body themselves declare it with `.Accepts<T>()`. Setup lives in `OpenApi/ApiDocumentationExtensions.cs`.
- Tests that read `IngestionQueue` directly: `new ServerFactory(..., runIngestionWorker: false)`.
- SDK (`sdk/dotnet`): never change the app's call (results and exceptions pass through, `throw;`), never throw SDK errors into the app (log them). Wire items in `Export/TelemetryItems.cs` must match the server's `IngestionValidator`. Keep dependencies on the lowest versions that work (Microsoft.Extensions.AI 10.x line). Export pipeline: `TelemetryQueue` → `TelemetryExporter` (hosted service, batching) → `TelemetrySender` (HTTP, never throws, throttled logs via `LogThrottle`). Tests use `FakeChatClient`, `FakeHttpHandler`, `CapturingLoggerProvider`, and `ManualTimeProvider` (or `FakeTimeProvider` when timers are involved). `server/tests/.../EndToEnd` runs the real SDK against the real server.
- Read config in DI factories (`sp => ...`), not via `builder.Configuration` before `Build()`, so test overrides apply.
- Time: inject `TimeProvider` (never `DateTime.UtcNow` in logic); tests use `FixedTimeProvider`.
- Start the server in tests with `ServerFactory` (migration OFF and no DB by default; pass a connection string / `migrateOnStartup: true` when needed).
- Server integration tests use the shared `PostgresFixture` (Testcontainers, one container per test run, one fresh database per test). **Docker Desktop must be running before `dotnet test`**: otherwise every server test (including `EndToEnd`) fails in ~0 ms with `DockerUnavailableException`. Starting Docker Desktop launches an app on the maintainer's machine, so ask first.
- Background services (`BackgroundService`): catch everything inside `ExecuteAsync` (since .NET 8 an escaping exception stops the whole host). Put shutdown work (flush/drain) in a `StopAsync` override after `base.StopAsync`, not at the end of `ExecuteAsync`: `ExecuteAsync` is started with `Task.Run` and may never run if the host stops right after starting.
- Timing-dependent tests: use `FakeTimeProvider` instead of real delays, and run them several times locally before pushing. After a push, check CI (`gh run list --limit 1`); a race can pass locally and fail on CI.
