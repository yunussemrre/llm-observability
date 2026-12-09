# 0004. Client-generated UUIDv7 identifiers

- Status: Accepted
- Date: 2026-12-09

## Context
Trace and observation IDs must be created on the SDK side. That way an observation can reference its trace before anything reaches the server, and retries are idempotent (same ID → upsert/ignore). The brief mentioned GUID or ULID. We also want efficient B-tree indexes and future OpenTelemetry compatibility (OTel trace IDs are 16 bytes).

## Decision
Use **UUID version 7** (RFC 9562) for `Trace.Id` and `Observation.Id`, generated with **`Guid.CreateVersion7()`** (built into .NET 9+). They are stored in PostgreSQL as native **`uuid`** (16 bytes) and sent in JSON in the standard `8-4-4-4-12` string form.
The server rejects IDs that are not valid UUIDs. Server-owned entities (Project, ApiKey, ModelPrice) also use UUIDv7 for consistency.

Alternatives:
- *ULID:* also time-ordered and readable, but needs an extra package (or custom code), and either a `text` column (bigger, slower) or a conversion to `uuid`.
- *Random UUIDv4:* random inserts fragment the B-tree index and the ID carries no time order.
- *Free-form strings:* most flexible, but variable-length keys, weaker indexes, and more validation edge cases.

## Consequences
- Time-ordered keys make index inserts mostly append-only. IDs also sort roughly by creation time.
- Same size as an OTel trace ID, which keeps a future OTLP mapping simple.
- No extra dependency in the SDK.
- The timestamp inside the ID reveals creation time (millisecond precision). Acceptable for this use case.
