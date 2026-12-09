namespace LlmObservability.Server.Domain;

/// <summary>A logical application whose LLM calls are tracked. Each project has its own API keys.</summary>
public sealed class Project
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public required string Name { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<ApiKey> ApiKeys { get; set; } = [];
}
