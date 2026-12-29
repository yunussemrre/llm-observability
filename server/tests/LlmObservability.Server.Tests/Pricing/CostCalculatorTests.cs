using LlmObservability.Server.Domain;
using LlmObservability.Server.Pricing;

namespace LlmObservability.Server.Tests.Pricing;

public sealed class CostCalculatorTests
{
    private static readonly DateTime Jan2025 = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Call = new(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc);

    private static ModelPrice Price(string pattern, decimal input, decimal output, DateTime? validFrom = null) => new()
    {
        ModelPattern = pattern,
        InputPricePer1M = input,
        OutputPricePer1M = output,
        ValidFrom = validFrom ?? Jan2025,
    };

    private static Observation Obs(string? model, long? input = 1000, long? output = 500, decimal? cost = null) => new()
    {
        Model = model,
        InputTokens = input,
        OutputTokens = output,
        StartTime = Call,
        Cost = cost,
    };

    [Fact]
    public void FindPrice_exact_name_matches()
    {
        var price = Price("gpt-4o-mini", 1, 2);

        Assert.Same(price, CostCalculator.FindPrice("gpt-4o-mini", Call, [price]));
    }

    [Fact]
    public void FindPrice_prefix_pattern_matches_dated_model_names()
    {
        var price = Price("gpt-4o-mini*", 1, 2);

        Assert.Same(price, CostCalculator.FindPrice("gpt-4o-mini-2024-07-18", Call, [price]));
    }

    [Fact]
    public void FindPrice_ignores_case()
    {
        var price = Price("gpt-4o*", 1, 2);

        Assert.Same(price, CostCalculator.FindPrice("GPT-4o", Call, [price]));
    }

    [Fact]
    public void FindPrice_returns_null_when_nothing_matches_or_model_is_missing()
    {
        var prices = new[] { Price("gpt-4o*", 1, 2) };

        Assert.Null(CostCalculator.FindPrice("llama3.2", Call, prices));
        Assert.Null(CostCalculator.FindPrice(null, Call, prices));
        Assert.Null(CostCalculator.FindPrice("  ", Call, prices));
    }

    [Fact]
    public void FindPrice_longer_prefix_beats_shorter_prefix()
    {
        var general = Price("gpt-4o*", 2.5m, 10);
        var mini = Price("gpt-4o-mini*", 0.15m, 0.6m);

        Assert.Same(mini, CostCalculator.FindPrice("gpt-4o-mini-2024-07-18", Call, [general, mini]));
        Assert.Same(general, CostCalculator.FindPrice("gpt-4o-2024-08-06", Call, [mini, general]));
    }

    [Fact]
    public void FindPrice_exact_name_beats_prefix()
    {
        var prefix = Price("gpt-4o*", 2.5m, 10);
        var exact = Price("gpt-4o", 9, 9);

        Assert.Same(exact, CostCalculator.FindPrice("gpt-4o", Call, [prefix, exact]));
    }

    [Fact]
    public void FindPrice_ignores_prices_that_start_after_the_call()
    {
        var future = Price("gpt-4o*", 1, 1, validFrom: Call.AddDays(1));

        Assert.Null(CostCalculator.FindPrice("gpt-4o", Call, [future]));
    }

    [Fact]
    public void FindPrice_uses_the_latest_price_that_was_already_valid()
    {
        var old = Price("gpt-4o*", 5, 15, validFrom: Jan2025);
        var current = Price("gpt-4o*", 2.5m, 10, validFrom: Jan2025.AddMonths(6));
        var future = Price("gpt-4o*", 1, 1, validFrom: Call.AddDays(30));

        Assert.Same(current, CostCalculator.FindPrice("gpt-4o", Call, [old, future, current]));
        Assert.Same(old, CostCalculator.FindPrice("gpt-4o", Jan2025.AddMonths(2), [old, future, current]));
    }

    [Fact]
    public void FindPrice_price_valid_from_exactly_the_call_time_applies()
    {
        var price = Price("gpt-4o*", 1, 2, validFrom: Call);

        Assert.Same(price, CostCalculator.FindPrice("gpt-4o", Call, [price]));
    }

    [Fact]
    public void Calculate_multiplies_tokens_by_the_price_per_million()
    {
        var price = Price("gpt-4o-mini*", 0.15m, 0.60m);

        // 1000 * 0.15 / 1M + 500 * 0.60 / 1M = 0.00015 + 0.0003
        Assert.Equal(0.00045m, CostCalculator.Calculate(price, 1000, 500));
    }

    [Fact]
    public void Calculate_treats_one_missing_count_as_zero_and_both_missing_as_unknown()
    {
        var price = Price("m*", 1, 2);

        Assert.Equal(0.000002m, CostCalculator.Calculate(price, null, 1));
        Assert.Null(CostCalculator.Calculate(price, null, null));
    }

    [Fact]
    public void Apply_sets_the_calculated_cost()
    {
        var observation = Obs("gpt-4o-mini");

        CostCalculator.Apply(observation, [Price("gpt-4o-mini*", 0.15m, 0.60m)]);

        Assert.Equal(0.00045m, observation.Cost);
    }

    [Fact]
    public void Apply_keeps_a_cost_the_client_sent()
    {
        var observation = Obs("gpt-4o-mini", cost: 1.23m);

        CostCalculator.Apply(observation, [Price("gpt-4o-mini*", 0.15m, 0.60m)]);

        Assert.Equal(1.23m, observation.Cost);
    }

    [Fact]
    public void Apply_keeps_a_client_sent_zero_cost()
    {
        var observation = Obs("gpt-4o-mini", cost: 0m);

        CostCalculator.Apply(observation, [Price("gpt-4o-mini*", 0.15m, 0.60m)]);

        Assert.Equal(0m, observation.Cost);
    }

    [Fact]
    public void Apply_leaves_cost_null_for_an_unpriced_model_or_missing_tokens()
    {
        var local = Obs("llama3.2");
        var noTokens = Obs("gpt-4o-mini", input: null, output: null);
        var prices = new[] { Price("gpt-4o-mini*", 0.15m, 0.60m) };

        CostCalculator.Apply(local, prices);
        CostCalculator.Apply(noTokens, prices);

        Assert.Null(local.Cost);
        Assert.Null(noTokens.Cost);
    }
}
