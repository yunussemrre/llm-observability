using LlmObservability.Server.Domain;
using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Project> Projects => Set<Project>();

    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();

    public DbSet<Trace> Traces => Set<Trace>();

    public DbSet<Observation> Observations => Set<Observation>();

    public DbSet<ModelPrice> ModelPrices => Set<ModelPrice>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Picks up every IEntityTypeConfiguration<T> in this assembly (Data/Configurations).
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
