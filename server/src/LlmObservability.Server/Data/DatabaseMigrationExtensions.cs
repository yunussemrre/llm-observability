using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.Data;

internal static class DatabaseMigrationExtensions
{
    /// <summary>
    /// Applies pending EF Core migrations before the server starts accepting requests,
    /// if <see cref="ServerConstants.MigrateOnStartupKey"/> is enabled.
    /// </summary>
    /// <remarks>
    /// Meant for development and single-instance self-hosting. For larger deployments, keep the switch off
    /// and apply migrations as a separate step (migration bundle or SQL script), as the EF Core docs recommend.
    /// A failure is not caught on purpose: the app stops instead of running against the wrong schema.
    /// </remarks>
    public static async Task MigrateDatabaseIfEnabledAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>(ServerConstants.MigrateOnStartupKey))
        {
            app.Logger.LogInformation("Automatic database migration is disabled ({Key}=false).", ServerConstants.MigrateOnStartupKey);
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        app.Logger.LogInformation("Applying pending database migrations...");
        await db.Database.MigrateAsync(app.Lifetime.ApplicationStopping);
        app.Logger.LogInformation("Database schema is up to date.");
    }
}
