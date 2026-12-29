# Contributing

Thanks for your interest! The project is in early development. Issues and ideas are welcome.

## Setup
1. Install the .NET SDK 10.0.405+ (see `global.json`), Docker, and Node 24 (see `.nvmrc`, needed only for `web/`).
2. Start PostgreSQL:
   ```bash
   cp deploy/.env.example deploy/.env
   docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --wait postgres
   ```
3. Build and test:
   ```bash
   dotnet build LlmObservability.slnx
   dotnet test --solution LlmObservability.slnx
   ```

## Guidelines
- Keep changes small: one issue per pull request.
- Use [Conventional Commits](https://www.conventionalcommits.org/): `feat(server): …`, `fix(sdk): …`, `docs: …`, `chore: …`, `test: …`, `ci: …`.
- The build treats warnings as errors and enforces `.editorconfig` code style.
- Add or update tests with every behavior change.
- Significant architectural changes need an ADR in [`docs/decisions`](docs/decisions) (copy `0000-template.md`).
- Never commit secrets. Use `deploy/.env` (git-ignored) or `dotnet user-secrets`.
- NuGet package versions go in `Directory.Packages.props` only.
