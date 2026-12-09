# 0008. Out-of-order ingestion: FK to trace with stub traces, no FK to parent observation

- Status: Accepted
- Date: 2026-12-09

## Context
The SDK ships traces and observations in background batches. Order is not guaranteed:
- An observation (LLM call) usually finishes **before** its trace, because the trace ends only when the whole unit of work ends. So the observation is often sent in an earlier batch.
- Retries can reorder batches.
- A child observation can arrive before its parent observation.

A foreign key (FK) makes the database reject a row that points to a row which doesn't exist (yet). We want referential integrity where it's cheap, without rejecting valid data that simply arrived early.

## Decision
- **`observations.trace_id` has a FK to `traces.id`** (`ON DELETE CASCADE`).
  If an observation arrives before its trace, the ingestion worker (roadmap #6/#7) first inserts a **stub trace**: same id and project, `name = NULL`, `start_time` taken from the observation. When the real trace arrives later, the upsert fills in the remaining fields.
- **`observations.parent_observation_id` has no FK**, only an index. The tree is assembled at query time. A missing parent is shown as a top-level node.
- `observations.project_id` is a denormalized copy (no FK of its own); deleting a project cascades through `traces`.

Alternatives:
- *No FKs at all:* simplest for ingestion, but orphan observations could pile up and deletes would need manual cleanup.
- *FKs everywhere:* rejects valid early data, or forces the server to buffer items until their parents arrive (complex, memory-heavy).
- *Buffer and reorder on the server:* correct, but adds state and timeouts to the ingestion worker. Against the "simple first" rule.

## Consequences
- Every observation is guaranteed to belong to an existing trace, and deleting a trace or project removes its data.
- A trace may temporarily be a stub (no name/end time) until the real trace arrives. If it never arrives (e.g. the app crashed), the stub remains. The dashboard must handle `name = NULL` (e.g. show "(unnamed)").
- Observation trees can briefly have "dangling" parents. The UI treats them as roots.
