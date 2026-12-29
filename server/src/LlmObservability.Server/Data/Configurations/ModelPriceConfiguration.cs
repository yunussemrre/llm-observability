using LlmObservability.Server.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LlmObservability.Server.Data.Configurations;

internal sealed class ModelPriceConfiguration : IEntityTypeConfiguration<ModelPrice>
{
    // Seed rows need fixed ids and dates, so the migration is stable (HasData cannot use Guid.CreateVersion7()).
    private static readonly DateTime SeedValidFrom = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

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

        builder.HasData(
            Seed("00000000-0000-0000-0000-000000000001", "gpt-4o-mini*", 0.15m, 0.60m),
            Seed("00000000-0000-0000-0000-000000000002", "gpt-4o*", 2.50m, 10.00m),
            Seed("00000000-0000-0000-0000-000000000003", "gpt-4.1-nano*", 0.10m, 0.40m),
            Seed("00000000-0000-0000-0000-000000000004", "gpt-4.1-mini*", 0.40m, 1.60m),
            Seed("00000000-0000-0000-0000-000000000005", "gpt-4.1*", 2.00m, 8.00m),
            Seed("00000000-0000-0000-0000-000000000006", "o4-mini*", 1.10m, 4.40m),
            Seed("00000000-0000-0000-0000-000000000007", "claude-sonnet-4*", 3.00m, 15.00m),
            Seed("00000000-0000-0000-0000-000000000008", "claude-haiku-4-5*", 1.00m, 5.00m),
            Seed("00000000-0000-0000-0000-000000000009", "claude-opus-4-5*", 5.00m, 25.00m));
    }

    private static ModelPrice Seed(string id, string pattern, decimal input, decimal output) => new()
    {
        Id = Guid.Parse(id),
        ModelPattern = pattern,
        InputPricePer1M = input,
        OutputPricePer1M = output,
        Currency = "USD",
        ValidFrom = SeedValidFrom,
    };
}
