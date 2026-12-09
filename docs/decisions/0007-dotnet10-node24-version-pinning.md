# 0007. Toolchain versions and pinning

- Status: Accepted
- Date: 2026-12-09

## Context
The brief asks for the current stable/LTS version of every component, pinned in files. On 2026-12-09, .NET 8 LTS has reached end of support (November 2026). .NET 11 is out, but it is an STS release. Node 22 is in maintenance LTS, and Node 24 is the active LTS.

## Decision
| Tool | Version | Pinned in |
|---|---|---|
| .NET SDK | 10.0.405 (`rollForward: latestFeature`) | `global.json` |
| Target framework | `net10.0` (LTS, supported until Nov 2028) | `Directory.Build.props` |
| Node.js | 24 LTS | `.nvmrc` (+ `engines` in `web/package.json` later) |
| PostgreSQL | 18 | `deploy/docker-compose.yml` (see ADR 0002) |
| Test framework | xUnit v3 (4.x) on Microsoft Testing Platform | `Directory.Packages.props`, `global.json` (`test.runner`) |
| NuGet versions | all of them | `Directory.Packages.props` (Central Package Management) |

xUnit v3 4.x is built on Microsoft Testing Platform v2. On the .NET 10 SDK, `dotnet test` is switched to MTP through `global.json`. That's why the command is `dotnet test --solution LlmObservability.slnx`. We don't add the legacy VSTest packages, so there are fewer dependencies.

Alternatives: stay on .NET 8 (unsupported, rejected), or move to .NET 11 (STS, shorter support window, rejected for a library others will depend on). Multi-targeting the SDK package to older frameworks can be revisited before v0.1.0 if users ask.

## Consequences
- Everyone (and CI) builds with the same SDK and test runner.
- Contributors must install the .NET 10 SDK and Node 24.
- Version bumps are explicit, reviewable one-line changes.
