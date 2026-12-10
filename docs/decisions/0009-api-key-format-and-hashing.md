# 0009. API key format and hashing: random 256-bit keys, plain SHA-256 lookup

- Status: Accepted
- Date: 2026-12-10

## Context
SDKs send a project API key on every ingestion request (`x-api-key`). The server must:
- never store the key itself (a database leak must not leak working keys),
- validate a key on every request quickly, and
- let users tell keys apart in the UI without exposing them.

Password storage guidance (salt + slow hash such as bcrypt/Argon2) exists because human-chosen passwords have low entropy and can be guessed offline. We need to decide whether that applies to machine-generated API keys.

## Decision
- **Format:** `llmobs_` + 32 bytes from `RandomNumberGenerator` encoded as base64url (43 chars), 50 characters in total. The prefix makes leaked keys recognizable and detectable by secret scanners. Same idea as `ghp_` (GitHub) or `sk_live_` (Stripe).
- **Storage:** only `KeyHash` = lowercase hex **SHA-256** of the full key (unique index), plus `KeyPrefix` = the first 15 characters (prefix + 8 secret characters) for display.
- **Validation:** cheap format check first (prefix + length), then `SHA-256(key)` and an indexed lookup of `key_hash` with `revoked_at IS NULL`.
- The full key is returned **once** at creation and never logged or stored.

Why not salt / bcrypt / Argon2:
- A 256-bit random key can't be brute-forced (~2^256 guesses), so slowing down guesses adds no security.
- A per-key salt would make the hash impossible to look up directly. Every request would have to test every key.
- A slow hash would add latency to every ingestion request.

Alternatives:
- *bcrypt/Argon2 with salt:* right for passwords, wrong for high-entropy keys (see above).
- *HMAC-SHA256 with a server-side secret ("pepper"):* extra protection if the DB leaks *and* keys were weak. Ours aren't, and it adds a secret to manage and rotate. Can be added later without changing the key format.
- *Storing keys encrypted (reversible):* the server would hold a decryption key; a breach of both leaks all keys. No benefit, since we never need the key back.

Timing attacks: we never compare the secret itself. The database compares hashes, and learning anything about a SHA-256 hash doesn't help recover the key. So no constant-time comparison is needed on this path.

## Consequences
- A database leak exposes only hashes and display prefixes, which can't be used to authenticate.
- Validation is one hash and one indexed lookup, cheap enough for every request.
- Lost keys can't be recovered, only revoked and replaced (intended).
- If key entropy were ever reduced (e.g. user-chosen keys), this decision must be revisited.
