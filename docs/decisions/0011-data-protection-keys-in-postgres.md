# 0011. Data Protection keys in PostgreSQL

- Status: Accepted
- Date: 2026-12-29

## Context
The admin session cookie (ADR 0005) is encrypted with ASP.NET Core Data Protection keys. By default a container keeps them in its own file system, so every new container (an upgrade, a changed setting) creates new keys and signs the admin out. The Docker setup (roadmap #27) needs a place for the keys that outlives the container.

## Decision
- The keys are stored in our database, table `data_protection_keys`, through the official package `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` (`PersistKeysToDbContext<AppDbContext>`).
- The application name is fixed (`ServerConstants.ServiceName`). The default depends on the folder the app runs from, and a different name makes old cookies unreadable.

Alternatives:
- *A Docker volume with key files:* a second thing to back up, file permissions for the non-root user, and every replica needs the same volume.
- *Do nothing:* the admin signs in again after each upgrade. Harmless, but it looks like a bug.

## Consequences
- Sessions survive restarts, new containers and upgrades. Several server replicas would share the keys.
- **Security trade-off:** the keys are not encrypted at rest (ASP.NET Core logs a warning when it creates one). Whoever can read the database or a backup can forge an admin cookie, also after the admin password changed. That person can already read every prompt and response, but a forged session additionally allows creating and revoking API keys. Treat database backups as secrets.
- To invalidate every session (for example after a leaked backup): delete the rows of `data_protection_keys` and restart the server.
- Signing in needs the migrated database. Tests without a database use in-memory keys (`ServerFactory`).
- Encrypting the keys with a certificate (`ProtectKeysWithCertificate`) can be added later without changing the storage.
