namespace LlmObservability.Server.Domain;

/// <summary>
/// Price of a model, used by the server to calculate observation cost.
/// Seed data and matching logic come in roadmap #23.
/// </summary>
public sealed class ModelPrice
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Model name or prefix pattern, e.g. "gpt-4o-mini" or "gpt-4o*".</summary>
    public required string ModelPattern { get; set; }

    public decimal InputPricePer1M { get; set; }

    public decimal OutputPricePer1M { get; set; }

    public string Currency { get; set; } = "USD";

    /// <summary>The price applies to calls starting at or after this time.</summary>
    public DateTime ValidFrom { get; set; }
}
