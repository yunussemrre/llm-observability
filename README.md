# LLM Observability for .NET

> Working name. Status: **pre-release**, heading for v0.1.0. APIs can still change.

A self-hosted, open-source (MIT) observability platform for .NET apps that use LLMs.
Add one line to your `IChatClient` pipeline and see every model call in a dashboard: prompt, response, tokens, cost, latency and errors.

![Dashboard tour: overview, trace list, a failed agent step and the final answer](docs/images/demo.gif)

## Why
LLM features are a black box: which prompt produced which answer, how much it cost, why it was slow. Tools like Langfuse and Helicone exist, but they focus on Python and JS. This project aims to be a first-class, easy-to-host option for the .NET ecosystem (`Microsoft.Extensions.AI`, later Semantic Kernel).

- **Traces:** group the calls of one request, with a timeline of nested steps, inputs, outputs and errors.
- **Cost and usage:** per day, model and user. Costs are estimates from list prices: cached input, batch discounts and surcharges for very long prompts are not included. Models without a known price show no cost.
- **Safe for your app:** calls are sent in the background, and SDK problems never reach your code.
- **Your data stays with you:** one PostgreSQL database on your own machine. Prompts and responses can be left out (`CaptureContent = false`).

## Quickstart
You need Docker and git. For step 3 you also need the .NET SDK 10.0.405 or later, and either an OpenAI key or [Ollama](https://ollama.com).

**1. Start the platform.** Copy the settings file, change the two passwords in `deploy/.env`, then start:

```bash
git clone https://github.com/yunussemrre/llm-observability.git
cd llm-observability
cp deploy/.env.example deploy/.env
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait
```

The first start downloads and builds the images, which can take several minutes.

**2. Create an API key.** Open http://localhost:3000, sign in with `ADMIN_USERNAME` and `ADMIN_PASSWORD` from `deploy/.env`, open **Settings** and create a key. It is shown only once.

**3. Send your first trace** with the sample app:

```bash
cd samples/LlmObservability.Samples.Console
dotnet user-secrets set "LlmObservability:Endpoint" "http://localhost:5080"
dotnet user-secrets set "LlmObservability:ApiKey" "<your llmobs_ key>"

# OpenAI
dotnet user-secrets set "OpenAI:ApiKey" "<your OpenAI key>"
# or Ollama, free and local (first: ollama pull llama3.2)
dotnet user-secrets set "OpenAI:Endpoint" "http://localhost:11434/v1"
dotnet user-secrets set "OpenAI:Model" "llama3.2"

dotnet run
```

The trace shows up under **Traces** within a few seconds.

No LLM at hand? Send the [demo data](samples/demo-data) instead: one `curl` command, eight example traces. They are dated 22 December 2026; look for them under **Traces**.

## Use it in your app
The NuGet package is not published yet. Until v0.1.0, reference the project `sdk/dotnet/src/LlmObservability.Sdk`.

```csharp
builder.Services.AddLlmObservability(o =>
{
    o.Endpoint = new Uri("http://localhost:5080");
    o.ApiKey = builder.Configuration["LlmObservability:ApiKey"]; // never hard-code the key
});

builder.Services.AddChatClient(innerClient).UseLlmObservability();
```

Options, traces, streaming and guarantees: [SDK documentation](sdk/dotnet/src/LlmObservability.Sdk/README.md).

## How it works

```mermaid
flowchart LR
    APP["Your .NET app<br/>IChatClient + SDK"] -->|"batches, API key"| API["Server<br/>ASP.NET Core"]
    API --> DB[("PostgreSQL")]
    WEB["Dashboard<br/>Next.js"] -->|"admin session"| API
    YOU(["You"]) --> WEB
```

More detail: [architecture](docs/architecture.md), [decisions (ADRs)](docs/decisions), [roadmap](docs/roadmap.md).

## Before you expose it to a network
- Change both passwords in `deploy/.env`. The database password is applied only when the database is first created.
- The dashboard and the server speak plain HTTP. Put a reverse proxy with HTTPS in front of them.
- Treat database backups as secrets: they contain prompts, responses and the session keys ([ADR 0011](docs/decisions/0011-data-protection-keys-in-postgres.md)).

## Components
| Folder | What |
|---|---|
| [`sdk/dotnet`](sdk/dotnet) | `LlmObservability.Sdk`: records `IChatClient` calls and ships them in the background |
| [`server`](server) | ASP.NET Core + EF Core + PostgreSQL: ingestion API and query API |
| [`web`](web) | Next.js dashboard |
| [`samples`](samples) | Console app using the SDK, demo data |
| [`deploy`](deploy) | docker-compose: PostgreSQL, server and dashboard |

## Contributing
Issues and pull requests are welcome. Setup and guidelines: [CONTRIBUTING.md](CONTRIBUTING.md).

## License
[MIT](LICENSE)
