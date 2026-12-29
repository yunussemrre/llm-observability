# 0010. Dev-only bootstrap of a default project and API key

- Status: Accepted
- Date: 2026-12-16

## Context
Projects and API keys can only be created through the settings UI and endpoints of roadmap #26. The console sample (#16) needs a valid key much earlier, and a new developer needs a way to try the SDK against a fresh local server.

## Decision
- A config switch `Bootstrap:CreateDefaultProject` (default off, on only in `appsettings.Development.json`).
- When on, after the migration step, if the database has **no project at all**, the server creates the project "Default" and one API key through the normal `ApiKeyService` (only the hash is stored, ADR 0009).
- The plain key is written to the console **once** (`Console.WriteLine`, not the logger, so it never reaches log files or log providers). On the next start a project exists, so nothing is created or shown.
- A lost key is replaced by deleting the dev database, or later by #26.

Alternatives:
- *Build the project/key endpoints first (part of #26):* the right long-term answer but grows #16 a lot; the web part stays in #26 anyway.
- *Manual SQL:* not reproducible for other developers, and the key hashing is easy to get wrong by hand.
- *A fixed well-known dev key:* a predictable secret that could leak into real deployments.

## Consequences
- Production and Docker defaults are unchanged (switch off).
- Not a security hole by itself: it only runs when the switch is on and the database is empty.
- Can be removed or kept as a convenience once #26 exists.

## Update (2026-12-29, roadmap #27)
There is no screen to create a project yet, so a clean Docker install would have nothing to open. The switch is now split:
- `Bootstrap:CreateDefaultProject` only creates the project. On in development **and in `deploy/docker-compose.yml`**.
- `Bootstrap:PrintApiKey` also creates a key and prints it. On in development only: Docker stores console output in log files. Docker users create the key on the Settings page.
