using LlmObservability.Server.Data.Configurations;
using LlmObservability.Server.Pricing;

namespace LlmObservability.Server.Tests.Pricing;

/// <summary>The built-in price list must find the right row, and must not guess for models it does not know.</summary>
public sealed class SeedPricesTests
{
    private static readonly DateTime Call = new(2026, 12, 30, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("gpt-4o", 2.50, 10)]
    [InlineData("gpt-4o-2024-08-06", 2.50, 10)]
    [InlineData("gpt-4o-mini-2024-07-18", 0.15, 0.60)]
    [InlineData("gpt-5.4-2026-03-05", 2.50, 15)]
    [InlineData("gpt-5.4-pro", 30, 180)]
    [InlineData("gpt-6.2-sol", 2, 10)]
    [InlineData("claude-opus-4-20250514", 15, 75)]
    [InlineData("claude-opus-4-5-20251101", 5, 25)]
    [InlineData("claude-opus-5-6", 4, 20)]
    [InlineData("claude-haiku-5-5", 0.10, 0.50)]
    public void Known_model_gets_its_own_price(string model, double input, double output)
    {
        var price = CostCalculator.FindPrice(model, Call, ModelPriceConfiguration.SeedPrices);

        Assert.NotNull(price);
        Assert.Equal((decimal)input, price.InputPricePer1M);
        Assert.Equal((decimal)output, price.OutputPricePer1M);
    }

    [Theory]
    [InlineData("gpt-4o-audio-preview")]
    [InlineData("claude-opus-5-9")]
    [InlineData("llama3.2")]
    public void Unknown_variant_gets_no_price_instead_of_a_wrong_one(string model) =>
        Assert.Null(CostCalculator.FindPrice(model, Call, ModelPriceConfiguration.SeedPrices));
}
