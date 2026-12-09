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
