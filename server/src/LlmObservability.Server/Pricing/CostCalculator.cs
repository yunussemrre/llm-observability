using LlmObservability.Server.Domain;

namespace LlmObservability.Server.Pricing;

/// <summary>
/// Pure price lookup and cost math (no database, no clock), so every rule is unit-testable.
/// A <see cref="ModelPrice.ModelPattern"/> is either an exact model name or a prefix ending in "*".
/// Matching ignores case. The most specific pattern wins (exact beats prefix, longer prefix beats shorter),
/// and among prices of the same pattern the latest <see cref="ModelPrice.ValidFrom"/> not after the call wins.
/// </summary>
internal static class CostCalculator
{
    private const decimal TokensPerPriceUnit = 1_000_000m;

    public static ModelPrice? FindPrice(string? model, DateTime callTime, IEnumerable<ModelPrice> prices)
    {
        if (string.IsNullOrWhiteSpace(model))
        {
            return null;
        }

        return prices
            .Where(p => p.ValidFrom <= callTime)
            .Select(p => (Price: p, Specificity: Specificity(p.ModelPattern, model)))
            .Where(x => x.Specificity >= 0)
            .OrderByDescending(x => x.Specificity)
            .ThenByDescending(x => x.Price.ValidFrom)
            .Select(x => x.Price)
            .FirstOrDefault();
    }

    /// <summary>Null when the call has no token counts at all: an unknown cost is not the same as a free one.</summary>
    public static decimal? Calculate(ModelPrice price, long? inputTokens, long? outputTokens)
    {
        if (inputTokens is null && outputTokens is null)
        {
            return null;
        }

        return (((inputTokens ?? 0) * price.InputPricePer1M) + ((outputTokens ?? 0) * price.OutputPricePer1M))
            / TokensPerPriceUnit;
    }

    /// <summary>
    /// Fills <see cref="Observation.Cost"/> from the price table. A cost the client sent always wins, and a model
    /// with no matching price keeps a null cost (e.g. a local Ollama model).
    /// </summary>
    public static void Apply(Observation observation, IReadOnlyList<ModelPrice> prices)
    {
        if (observation.Cost is not null)
        {
            return;
        }

        var price = FindPrice(observation.Model, observation.StartTime, prices);
        if (price is null)
        {
            return;
        }

        observation.Cost = Calculate(price, observation.InputTokens, observation.OutputTokens);
        if (observation.Cost is not null)
        {
            observation.CostCurrency = price.Currency;
        }
    }

    /// <summary>-1 = no match; otherwise higher means more specific.</summary>
    private static int Specificity(string pattern, string model)
    {
        if (pattern.EndsWith('*'))
        {
            var prefix = pattern.AsSpan(0, pattern.Length - 1);
            return model.AsSpan().StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? prefix.Length : -1;
        }

        return string.Equals(pattern, model, StringComparison.OrdinalIgnoreCase) ? int.MaxValue : -1;
    }
}
