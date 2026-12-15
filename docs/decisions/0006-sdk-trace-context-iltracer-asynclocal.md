# 0006. SDK trace context: DI-provided ILlmTracer with AsyncLocal scope

- Status: Accepted
- Date: 2026-12-09

## Context
Users need to group several LLM calls under one named trace (e.g. "support-reply" for user 42). When they don't open one, each call should get its own automatic trace. The context must flow across `async/await` and must not leak between concurrent requests.

## Decision
- The SDK registers an **`ILlmTracer`** service in DI (via `AddLlmObservability`).
- `tracer.StartTrace(name, userId?, sessionId?, tags?, metadata?)` returns an **`IDisposable` trace scope**. Disposing it ends the trace and queues it for export.
- The current trace is kept in an **`AsyncLocal<T>`**. `ObservabilityChatClient` reads it. If none is set, it creates an automatic single-call trace.
- Nested scopes restore the previous trace on dispose.

```csharp
using var trace = tracer.StartTrace("support-reply", userId: "u-42");
var answer = await chatClient.GetResponseAsync(messages);   // recorded under "support-reply"
```

Alternatives:
- *Static API (`LlmObservability.StartTrace`):* convenient, but hidden global state is hard to test and configure.
- *`System.Diagnostics.Activity`-based context:* natural OTel alignment, but needs `ActivitySource`/listener management and interacts with other tracing in the app. Too complex for the MVP. An Activity bridge can come later with OTLP (Phase 3).

## Consequences
- Testable (inject a fake `ILlmTracer`) and idiomatic for ASP.NET Core apps.
- `AsyncLocal` flows correctly through `async` code. Parallel `Task`s started inside a scope share the trace, which is the intended behavior.
- Code outside DI (rare) needs to resolve `ILlmTracer` from the service provider.
- A later OTel bridge must map our trace scope to/from `Activity.Current`.

## Implementation notes (roadmap #13)
- `StartTrace` returns `ILlmTrace` (`IDisposable` with `Id` and `Name`). It is synchronous on purpose: a value written to an `AsyncLocal` inside an `async` method does not flow back to its caller, but a synchronous call writes into the caller's own context.
- The trace item is queued **once, on dispose**, with start and end time. Observations sent before that create a stub trace on the server (ADR 0008), which the trace item later fills. Alternative: send the trace at start and again at end, so long traces show up earlier; rejected for now (two items per trace, ordering concerns).
- `ObservabilityChatClient` reads the current trace when the call **starts**, so a stream that finishes later still lands in the right trace.
- Dispose only restores the context if the trace is the current one, and skips parents that already ended. Disposing out of order or twice does not corrupt the context or record twice.
- A task that outlives the trace scope still sees the ended trace (the `AsyncLocal` value was copied into it). Its calls are recorded under that trace; the server keeps the totals right because they are recomputed from observations (ADR 0010).
- An empty trace name throws `ArgumentException`: a coding mistake that shows up on the first run, unlike runtime telemetry problems, which are only logged.
- Spans inside a trace (`ParentObservationId`) are not part of #13.
