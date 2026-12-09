# 0002. PostgreSQL as the only datastore

- Status: Accepted
- Date: 2026-12-09

## Context
We store traces and observations: structured columns (time, model, tokens, cost, status) plus semi-structured payloads (prompt messages, outputs, model parameters, metadata). The dashboard needs filtered lists, time-range aggregations and percentiles (p95 latency). The product is self-hosted, so it must be easy to run with `docker compose up`. MVP volumes are small to medium (thousands to millions of rows).

## Decision
Use **PostgreSQL** (image `postgres:18-alpine`) with **EF Core** (Npgsql provider) as the only datastore.
- Semi-structured fields are stored as `jsonb`.
- Aggregations use plain SQL features (`date_trunc`, `percentile_cont`).
- Lists use cursor-based pagination on indexed `(ProjectId, StartTime DESC)`.

Version choice: PostgreSQL 18 is the newest major with patch releases. PostgreSQL 19 only has 19.0 published, so we wait for its first patch release before moving.

Alternatives:
- *ClickHouse:* great for analytics at large scale, but it adds a second database to operate and makes transactional upserts harder. Explicitly out of MVP scope. Can be added later for analytics if volume needs it.
- *SQLite:* simplest to run, but weak at concurrent writes and missing `jsonb`/percentile features we want.
- *MongoDB:* flexible documents, but weaker for relational queries and aggregations, and EF Core support is less mature.

## Consequences
- One well-known, free, easy-to-host database. `jsonb` gives schema flexibility where we need it.
- Integration tests run against real Postgres via Testcontainers (no in-memory fakes).
- At very high volume, analytics queries may get slow. Mitigations: denormalized trace totals, indexes, and later partitioning or a column store.
