using System.Globalization;
using LlmObservability.Server.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LlmObservability.Server.Data.Configurations;

internal sealed class ModelPriceConfiguration : IEntityTypeConfiguration<ModelPrice>
{
    // Seed rows need fixed ids and dates, so the migration is stable (HasData cannot use Guid.CreateVersion7()).
    private static readonly DateTime SeedValidFrom = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// USD per 1M tokens, standard tier. Every price was checked on 2026-12-30 against the providers' own pages:
    /// https://developers.openai.com/api/docs/pricing (and the model pages of o4-mini and gpt-4.1-nano) and
    /// https://platform.claude.com/docs/en/about-claude/pricing.
    /// Numbers are part of the row ids: append new models at the end, never renumber.
    /// Not modelled: cached input, batch discounts and the higher price of very long prompts.
    /// </summary>
    internal static readonly ModelPrice[] SeedPrices =
    [
        .. Seed(1, "gpt-4o-mini", 0.15m, 0.60m),
        .. Seed(2, "gpt-4o", 2.50m, 10.00m),
        .. Seed(3, "gpt-4.1-nano", 0.10m, 0.40m),
        .. Seed(4, "gpt-4.1-mini", 0.40m, 1.60m),
        .. Seed(5, "gpt-4.1", 2.00m, 8.00m),
        .. Seed(6, "o4-mini", 1.10m, 4.40m),
        .. Seed(7, "claude-sonnet-4", 3.00m, 15.00m),
        .. Seed(8, "claude-haiku-4-5", 1.00m, 5.00m),
        .. Seed(9, "claude-opus-4-5", 5.00m, 25.00m),

        .. Seed(10, "gpt-6.3-astra", 8.00m, 40.00m),
        .. Seed(11, "gpt-6.2-astra", 8.00m, 40.00m),
        .. Seed(12, "gpt-6.2-sol", 2.00m, 10.00m),
        .. Seed(13, "gpt-6.1-sol", 2.00m, 10.00m),
        .. Seed(14, "gpt-6.1-terra", 1.00m, 5.00m),
        .. Seed(15, "gpt-6-astra", 10.00m, 50.00m),
        .. Seed(16, "gpt-6-sol", 2.00m, 10.00m),
        .. Seed(17, "gpt-6-luna", 0.10m, 0.50m),
        .. Seed(18, "gpt-5.6-sol", 5.00m, 30.00m),
        .. Seed(19, "gpt-5.6-terra", 2.00m, 12.00m),
        .. Seed(20, "gpt-5.6-luna", 0.20m, 1.20m),
        .. Seed(21, "gpt-5.5", 5.00m, 30.00m),
        .. Seed(22, "gpt-5.5-pro", 30.00m, 180.00m),
        .. Seed(23, "gpt-5.4", 2.50m, 15.00m),
        .. Seed(24, "gpt-5.4-pro", 30.00m, 180.00m),
        .. Seed(25, "gpt-5.4-mini", 0.75m, 4.50m),
        .. Seed(26, "gpt-5.4-nano", 0.20m, 1.25m),
        .. Seed(27, "gpt-5.2", 1.75m, 14.00m),
        .. Seed(28, "gpt-5.2-pro", 21.00m, 168.00m),
        .. Seed(29, "gpt-5.1", 1.25m, 10.00m),

        .. Seed(30, "claude-fable-5-2", 8.00m, 40.00m),
        .. Seed(31, "claude-fable-5-1", 10.00m, 50.00m),
        .. Seed(32, "claude-fable-5", 10.00m, 50.00m),
        .. Seed(33, "claude-opus-5-6", 4.00m, 20.00m),
        .. Seed(34, "claude-opus-5-5", 4.00m, 20.00m),
        .. Seed(35, "claude-opus-5", 5.00m, 25.00m),
        .. Seed(36, "claude-opus-4-8", 5.00m, 25.00m),
        .. Seed(37, "claude-opus-4-7", 5.00m, 25.00m),
        .. Seed(38, "claude-opus-4-6", 5.00m, 25.00m),
        .. Seed(39, "claude-opus-4-1", 15.00m, 75.00m),
        .. Seed(40, "claude-opus-4", 15.00m, 75.00m),
        .. Seed(41, "claude-sonnet-5-6", 2.00m, 10.00m),
        .. Seed(42, "claude-sonnet-5-5", 2.00m, 10.00m),
        .. Seed(43, "claude-sonnet-5", 2.00m, 10.00m),
        .. Seed(44, "claude-sonnet-4-6", 3.00m, 15.00m),
        .. Seed(45, "claude-sonnet-4-5", 3.00m, 15.00m),
        .. Seed(46, "claude-haiku-5-5", 0.10m, 0.50m),
    ];

    public void Configure(EntityTypeBuilder<ModelPrice> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.ModelPattern).HasMaxLength(200);
        builder.Property(p => p.Currency).HasMaxLength(3);

        // Explicit names: the snake_case convention would produce "..._per1m".
        builder.Property(p => p.InputPricePer1M).HasPrecision(18, 6).HasColumnName("input_price_per_1m");
        builder.Property(p => p.OutputPricePer1M).HasPrecision(18, 6).HasColumnName("output_price_per_1m");

        builder.HasIndex(p => new { p.ModelPattern, p.ValidFrom });

        builder.HasData(SeedPrices);
    }

    /// <summary>
    /// Two rows per model: its exact name and its dated snapshots ("gpt-4o-2024-08-06"). A plain "gpt-4o*" would also
    /// match differently priced models such as "gpt-4o-audio-preview": no cost is better than a wrong one.
    /// </summary>
    private static ModelPrice[] Seed(int number, string model, decimal input, decimal output) =>
        [Row(number, model, input, output), Row(1000 + number, $"{model}-20*", input, output)];

    private static ModelPrice Row(int id, string pattern, decimal input, decimal output) => new()
    {
        Id = Guid.Parse(string.Create(CultureInfo.InvariantCulture, $"00000000-0000-0000-0000-{id:D12}")),
        ModelPattern = pattern,
        InputPricePer1M = input,
        OutputPricePer1M = output,
        Currency = "USD",
        ValidFrom = SeedValidFrom,
    };
}
