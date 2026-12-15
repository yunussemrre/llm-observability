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

Connecting an `IChatClient` (`.UseLlmObservability()`) is documented before the first release (v0.1.0).
