# LlmObservability.Sdk

.NET SDK for **LLM Observability**, a self-hosted, open-source (MIT) observability platform for LLM calls.

> Status: pre-release, under active development. The API is not stable yet.

The SDK wraps any `Microsoft.Extensions.AI` `IChatClient` and records every model call (prompt, response, tokens, latency, errors). It sends them in the background to your own server, never slowing down or breaking your app.

## Configuration

```csharp
builder.Services.AddLlmObservability(o =>
{
    o.Endpoint = new Uri("http://localhost:5080");
    o.ApiKey = builder.Configuration["LlmObservability:ApiKey"]; // never hard-code the key
});

// or bind a configuration section:
builder.Services.AddLlmObservability(builder.Configuration.GetSection("LlmObservability"));
```

| Option | Default | |
|---|---|---|
| `Endpoint` | (required) | Server URL, absolute `http`/`https`. |
| `ApiKey` | (required) | Project API key, starts with `llmobs_`. Env var: `LlmObservability__ApiKey`. |
| `CaptureContent` | `true` | Send prompts and responses. Set to `false` for sensitive data: only model, tokens, latency and errors are sent. |
| `MaxBatchSize` | `100` | Items per request to the server (1–500). |
| `FlushInterval` | `00:00:02` | How often a partial batch is sent. |
| `MaxQueueSize` | `10000` | Items kept in memory; the oldest are dropped when full. |

Options are validated when the app starts: a missing or invalid `Endpoint`/`ApiKey` stops the app with a clear error.

## Record your chat client

```csharp
builder.Services.AddChatClient(sp => openAiClient.GetChatClient("gpt-4o-mini").AsIChatClient())
    .UseLlmObservability();
```

Every call through this client is recorded: model, provider, token usage, latency, generation settings (temperature, max tokens, …), errors and, unless `CaptureContent` is `false`, the prompt and the response.

Streaming calls (`GetStreamingResponseAsync`) are recorded too. Each update reaches your code as soon as it arrives; the call is recorded once, when the stream ends. If you stop reading early, what was received so far is recorded as a successful call (token usage is usually missing, because providers send it with the last update).

## Group calls into a trace

By default every call gets its own trace. To see several calls as one unit of work (e.g. one support reply), open a trace with `ILlmTracer` (registered by `AddLlmObservability`):

```csharp
public sealed class SupportService(IChatClient chat, ILlmTracer tracer)
{
    public async Task<string> ReplyAsync(string userId, string question)
    {
        using var trace = tracer.StartTrace("support-reply", userId: userId, tags: ["support"]);
        var draft = await chat.GetResponseAsync(question);            // recorded under "support-reply"
        var final = await chat.GetResponseAsync($"Polish: {draft}");  // same trace
        return final.Text;
    }
}
```

- The trace follows the async flow (`AsyncLocal`): tasks started inside it share it, concurrent requests with their own traces don't mix.
- Disposing the trace ends it and queues it for sending. A trace opened inside another one takes over until it is disposed.
- `trace.Id` can go into your own logs to find the trace in the dashboard.
- Optional: `sessionId`, `tags` (up to 50) and `metadata` (stored as JSON). Values over the server limits are cut.

## Sending

A background service sends recorded calls to `POST {Endpoint}/api/v1/ingest` in batches: when `MaxBatchSize` items are waiting, or `FlushInterval` after the first one, whichever comes first. When the app stops, what is still queued is sent (for at most 5 seconds).

- The app must run on the .NET generic host (ASP.NET Core, `Host.CreateApplicationBuilder`, worker services); that is what starts the background service.
- Network errors, timeouts and HTTP 408, 429 and 5xx are retried up to 3 times with growing waits (1 s, 2 s, 4 s, or what `Retry-After` says, at most 30 s). After that, or on any other error such as a wrong API key, the batch is dropped and a warning is logged (at most once every 30 seconds).
- A batch over the server's size limit (HTTP 413) is split in half and resent; a single item that is still too big (usually a huge prompt) is dropped.
- The SDK uses a named `HttpClient`. To add a proxy or a handler:

```csharp
builder.Services.AddHttpClient(LlmObservabilityConstants.HttpClientName)
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { Proxy = new WebProxy("http://proxy:8080") });
```

## Guarantees

- **Your call is never changed.** Results pass through untouched; if the model call fails, you get exactly the same exception.
- **SDK problems stay inside the SDK.** They are logged (category `LlmObservability.Sdk`) and never thrown into your code.
- **Bounded memory.** Recorded calls wait in an in-memory queue of `MaxQueueSize` items; when it is full, the oldest are dropped and a warning is logged.
- **Shutdown is not held up.** Flushing on shutdown is limited to 5 seconds; the exporter never crashes your host.
