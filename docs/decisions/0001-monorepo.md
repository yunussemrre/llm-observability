# 0001. Monorepo with a single .NET solution

- Status: Accepted
- Date: 2026-12-09

## Context
The product has several parts that change together: the .NET SDK, the ASP.NET Core server, the Next.js dashboard, samples, deploy files and docs. The ingestion contract is shared between the SDK and the server. A change to it usually touches both sides plus the dashboard. The project has one maintainer.

## Decision
Keep everything in **one repository** (`sdk/dotnet`, `server`, `web`, `samples`, `deploy`, `docs`, `evaluator`).
All .NET projects belong to **one root solution, `LlmObservability.slnx`** (the new XML solution format). Shared settings live in `Directory.Build.props`. NuGet versions are managed centrally in `Directory.Packages.props` (Central Package Management).

The product name is kept in one place: the `ProductSlug` / `ProductDisplayName` MSBuild properties, plus one runtime constants class per side (`LlmObservabilityConstants`, `ServerConstants`). C# namespaces and project names can't be parameterized, so a future rename still needs one find/replace pass.

Alternatives:
- *Polyrepo (one repo per component):* independent versioning, but contract changes need coordinated PRs across repos. Too much overhead for one maintainer.
- *One solution per component:* repeats build settings and CI steps, and makes cross-cutting refactors harder.

## Consequences
- One `dotnet build` / `dotnet test` covers all .NET code. CI stays simple.
- An SDK/server contract change ships in a single atomic PR.
- Package versions can't drift between projects.
- The SDK is still released on its own as a NuGet package (via tags), so the monorepo doesn't force lock-step releases.
- CI must stay reasonably fast as components grow. Path filters can be added later if needed.
