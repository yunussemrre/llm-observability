# 0003. In-process Channel-based ingestion pipeline

- Status: Accepted
- Date: 2026-12-09

## Context
`POST /api/v1/ingest` is called by SDKs in the background of user apps. It must respond quickly and handle bursts. Writing every batch to the database on the request path would tie API latency to DB latency. We want async processing without running extra infrastructure in a self-hosted MVP.

## Decision
The ingestion endpoint **validates** the batch, writes the valid items to a **bounded `System.Threading.Channels.Channel<T>`**, and returns **`202 Accepted`** with `{ accepted, rejected[] }`.
A **`BackgroundService`** reads from the channel, groups items into batches, calculates cost, and **upserts** them into PostgreSQL (`ON CONFLICT` on the client-generated IDs).
When the channel is full, the endpoint returns **`503 Service Unavailable`** (with `Retry-After`) instead of buffering without limit. The SDK's retry handles it.

Alternatives:
- *Synchronous DB write per request:* simplest, but slow responses and poor burst handling.
- *External queue (RabbitMQ, Kafka, Redis Streams):* durable and scalable, but one more service to run and learn, which goes against the "5 minutes to self-host" goal.
- *Unbounded in-memory queue:* risks running out of memory under load.

## Consequences
- Fast, predictable ingestion latency and natural DB write batching.
- **Data in the channel is lost if the server process crashes** before it's written. Acceptable for observability data in the MVP. Idempotent IDs + SDK retries limit the impact of 503s.
- Single-instance design: horizontal scaling of the server would need an external queue. The channel sits behind a small interface boundary, so it can be replaced later.
- Graceful shutdown must drain the channel (the worker flushes on stop).
