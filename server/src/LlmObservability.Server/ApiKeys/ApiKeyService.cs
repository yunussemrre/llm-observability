using LlmObservability.Server.Data;
using LlmObservability.Server.Domain;
using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.ApiKeys;

/// <summary>Creates, finds and revokes project API keys. Only hashes are ever stored.</summary>
internal sealed class ApiKeyService(AppDbContext db, TimeProvider time)
{
    /// <summary>Minimum time between two <c>LastUsedAt</c> writes for the same key.</summary>
    public static readonly TimeSpan LastUsedUpdateInterval = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Creates a key for the project. The returned <see cref="CreatedApiKey.PlainKey"/> is the only time
    /// the full key is available; callers must show it once and never log or store it.
    /// </summary>
    public async Task<CreatedApiKey> CreateAsync(Guid projectId, string name, CancellationToken ct = default)
    {
        var generated = ApiKeyGenerator.Generate();
        var apiKey = new ApiKey
        {
            ProjectId = projectId,
            Name = name,
            KeyPrefix = generated.DisplayPrefix,
            KeyHash = generated.Hash,
            CreatedAt = time.GetUtcNow().UtcDateTime,
        };

        db.ApiKeys.Add(apiKey);
        await db.SaveChangesAsync(ct);

        return new CreatedApiKey(apiKey, generated.PlainKey);
    }

    /// <summary>
    /// Returns the key matching <paramref name="plainKey"/>, or null if it is malformed, unknown or revoked.
    /// </summary>
    public async Task<ApiKey?> FindActiveAsync(string? plainKey, CancellationToken ct = default)
    {
        if (!ApiKeyGenerator.HasValidFormat(plainKey))
        {
            return null;
        }

        // Look up by hash (unique index). Comparing hashes in the DB is safe against timing attacks:
        // learning something about a hash doesn't help an attacker recover the key (ADR 0009).
        var hash = ApiKeyGenerator.Hash(plainKey!);
        return await db.ApiKeys
            .AsNoTracking()
            .SingleOrDefaultAsync(k => k.KeyHash == hash && k.RevokedAt == null, ct);
    }

    /// <summary>
    /// Records that the key was used, but writes at most once per <see cref="LastUsedUpdateInterval"/> per key,
    /// so frequent SDK requests don't turn into a database write each time.
    /// </summary>
    public async Task TouchLastUsedAsync(ApiKey apiKey, CancellationToken ct = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var threshold = now - LastUsedUpdateInterval;
        if (apiKey.LastUsedAt is { } lastUsed && lastUsed >= threshold)
        {
            return; // recent enough, skip the write
        }

        // One UPDATE statement; the WHERE clause re-checks the condition in the database,
        // so concurrent requests can't move the timestamp more often than intended.
        await db.ApiKeys
            .Where(k => k.Id == apiKey.Id && (k.LastUsedAt == null || k.LastUsedAt < threshold))
            .ExecuteUpdateAsync(s => s.SetProperty(k => k.LastUsedAt, (DateTime?)now), ct);
    }

    /// <summary>Revokes the key. Returns false if it doesn't exist. Revoking twice keeps the first time.</summary>
    public async Task<bool> RevokeAsync(Guid apiKeyId, CancellationToken ct = default)
    {
        var apiKey = await db.ApiKeys.SingleOrDefaultAsync(k => k.Id == apiKeyId, ct);
        if (apiKey is null)
        {
            return false;
        }

        apiKey.RevokedAt ??= time.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

/// <param name="ApiKey">The stored entity (hash and display prefix only).</param>
/// <param name="PlainKey">The full key. Returned once, never stored.</param>
internal sealed record CreatedApiKey(ApiKey ApiKey, string PlainKey);
