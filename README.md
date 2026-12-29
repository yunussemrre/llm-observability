# LLM Observability for .NET

> Working name. Status: **early development, not usable yet.** Target: v0.1.0.

A self-hosted, open-source (MIT) observability platform for .NET apps that use LLMs.
Add one line to your `IChatClient` pipeline and see every model call in a dashboard: prompt, response, tokens, cost, latency and errors.

```csharp
// Planned API (not implemented yet)
builder.Services.AddLlmObservability(o =>
{
    o.Endpoint = new Uri("http://localhost:5080");
    o.ApiKey = builder.Configuration["LlmObservability:ApiKey"];
});

builder.Services.AddChatClient(innerClient).UseLlmObservability();
```

## Why
LLM features are a black box: which prompt produced which answer, how much it cost, why it was slow. Tools like Langfuse and Helicone exist, but they focus on Python and JS. This project aims to be a first-class, easy-to-host option for the .NET ecosystem (`Microsoft.Extensions.AI`, later Semantic Kernel).

## Components
| Folder | What |
|---|---|
| [`sdk/dotnet`](sdk/dotnet) | `LlmObservability.Sdk`: a `DelegatingChatClient` that records calls and ships them in the background |
| [`server`](server) | ASP.NET Core + EF Core + PostgreSQL: ingestion API and query API |
| [`web`](web) | Next.js dashboard |
| [`samples`](samples) | Console app using the SDK |
| [`deploy`](deploy) | docker-compose: PostgreSQL, server and dashboard |
| [`docs`](docs) | [Architecture](docs/architecture.md), [ADRs](docs/decisions), [roadmap](docs/roadmap.md) |

## Run it with Docker
```bash
cp deploy/.env.example deploy/.env   # change the passwords
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait
```
Open http://localhost:3000, sign in with `ADMIN_USERNAME` / `ADMIN_PASSWORD` and create an API key under Settings. Apps send their traces to http://localhost:5080. Database migrations run on startup.

## Development
Requirements: .NET SDK 10.0.405+, Docker, Node 24 (for the dashboard, later).

```bash
dotnet build LlmObservability.slnx
dotnet test --solution LlmObservability.slnx
```

See [CONTRIBUTING.md](CONTRIBUTING.md).

## License
[MIT](LICENSE)
