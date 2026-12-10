# Architecture

## Overview

```mermaid
flowchart TD
    subgraph App["User's .NET app"]
        CC["IChatClient"] --> OCC["ObservabilityChatClient<br/>(SDK, DelegatingChatClient)"]
        OCC -->|"measure: latency, tokens, model, errors"| Q["In-memory bounded queue"]
        Q --> EXP["Background exporter<br/>(batching, retry)"]
    end

    EXP -->|"POST /api/v1/ingest<br/>x-api-key"| ING

    subgraph Server["Server (ASP.NET Core)"]
        ING["Ingestion endpoint<br/>validate → 202 Accepted"] --> CH["Channel&lt;T&gt;"]
        CH --> WRK["BackgroundService<br/>cost calc + batch insert"]
        QAPI["Query API<br/>/api/v1/traces, /api/v1/metrics"]
    end

    WRK --> DB[("PostgreSQL")]
    QAPI --> DB

    WEB["Web dashboard (Next.js)"] -->|"same-origin /api proxy<br/>admin cookie"| QAPI
```

## Components

| Component | Folder | Stack | Responsibility |
|---|---|---|---|
| .NET SDK | `sdk/dotnet` | .NET 10, Microsoft.Extensions.AI | Capture LLM calls, ship them in batches in the background. Published to NuGet. |
| Server | `server` | ASP.NET Core 10, EF Core, PostgreSQL 18 | Ingestion API + Query API for the dashboard. |
| Web | `web` | Next.js, TypeScript, Tailwind, shadcn/ui, TanStack Query, Recharts | Trace list, trace detail, cost/token charts, settings. |
| Evaluator | `evaluator` | Python (Phase 4) | LLM-as-judge scoring. Out of MVP. |
| Deploy | `deploy` | Docker Compose | One-command self-hosting. |
| Samples | `samples` | .NET console | End-to-end usage example. |

## Core principles
1. **The SDK never slows down or crashes the host app.** All export work happens in the background. Queues are bounded (drop oldest + log), retries are limited, and SDK errors never surface to the caller.
2. **Ingestion returns fast.** The endpoint validates, enqueues, and returns `202 Accepted`. DB writes happen in a background worker ([ADR 0003](decisions/0003-channel-based-ingestion.md)).
3. **Idempotent.** IDs are generated client-side as UUIDv7 ([ADR 0004](decisions/0004-uuidv7-ids.md)). Duplicate IDs are upserted or ignored, so retries never create duplicates.
4. **OpenTelemetry-friendly.** Field names follow the OTel GenAI semantic conventions (`gen_ai.*`) where they apply, so OTLP ingestion can be added later.
5. **Single tenant, many projects.** One install hosts many projects, each with its own API keys. Only SHA-256 hashes of keys are stored ([ADR 0009](decisions/0009-api-key-format-and-hashing.md)). The dashboard is protected by one admin account ([ADR 0005](decisions/0005-dashboard-auth-env-admin-cookie.md)).

## Data model (initial)
`Project`, `ApiKey` (hash only), `Trace` (with denormalized totals), `Observation` (tree via `ParentObservationId`), `ModelPrice`. Entities: `server/src/LlmObservability.Server/Domain`. Mappings (column types, indexes, FKs): `Data/Configurations`. Tables and columns use snake_case. Out-of-order arrival of observations is handled with stub traces ([ADR 0008](decisions/0008-out-of-order-ingestion-stub-traces.md)).

## Decisions
See [decisions/](decisions/).
