using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.Data;

internal static class DbContextOptionsBuilderExtensions
{
    /// <summary>
    /// The one place that defines how <see cref="AppDbContext"/> talks to the database.
    /// Used by the app and by the tests, so both always run with the same settings.
    /// </summary>
    public static DbContextOptionsBuilder UseAppDatabase(this DbContextOptionsBuilder builder, string? connectionString) =>
        builder
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention();
}
