namespace LlmObservability.Server.Domain;

/// <summary>
/// A project API key used by SDKs on the ingestion endpoint.
/// The secret itself is never stored, only its hash (see <see cref="KeyHash"/>).
/// </summary>
public sealed class ApiKey
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid ProjectId { get; set; }

    public Project? Project { get; set; }

    /// <summary>Human-friendly label, e.g. "production backend".</summary>
    public required string Name { get; set; }

    /// <summary>First characters of the key, shown in the UI so users can recognize it.</summary>
    public required string KeyPrefix { get; set; }

    /// <summary>Lowercase hex SHA-256 hash of the full key (64 characters).</summary>
    public required string KeyHash { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? LastUsedAt { get; set; }

    public DateTime? RevokedAt { get; set; }
}
