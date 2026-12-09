using LlmObservability.Server.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LlmObservability.Server.Data.Configurations;

internal sealed class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.HasKey(k => k.Id);
        builder.Property(k => k.Id).ValueGeneratedNever();
        builder.Property(k => k.Name).HasMaxLength(200);
        builder.Property(k => k.KeyPrefix).HasMaxLength(32);
        builder.Property(k => k.KeyHash).HasMaxLength(64).IsFixedLength();

        // Every ingestion request looks up the key by its hash.
        builder.HasIndex(k => k.KeyHash).IsUnique();

        builder.HasOne(k => k.Project)
            .WithMany(p => p.ApiKeys)
            .HasForeignKey(k => k.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
