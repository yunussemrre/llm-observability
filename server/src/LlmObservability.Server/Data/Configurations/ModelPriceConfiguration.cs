using LlmObservability.Server.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LlmObservability.Server.Data.Configurations;

internal sealed class ModelPriceConfiguration : IEntityTypeConfiguration<ModelPrice>
{
    public void Configure(EntityTypeBuilder<ModelPrice> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.ModelPattern).HasMaxLength(200);
        builder.Property(p => p.Currency).HasMaxLength(3);
        builder.Property(p => p.InputPricePer1M).HasPrecision(18, 6);
        builder.Property(p => p.OutputPricePer1M).HasPrecision(18, 6);

        builder.HasIndex(p => new { p.ModelPattern, p.ValidFrom });
    }
}
