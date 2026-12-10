using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace LlmObservability.Server.Tests.Infrastructure;

/// <summary>
/// Starts the real server in memory for a test, with explicit settings.
/// Defaults: no database and automatic migration OFF, so tests that don't need Postgres never touch it
/// (the test environment is "Development", where migration is otherwise ON).
/// </summary>
public sealed class ServerFactory(string? connectionString = null, bool migrateOnStartup = false)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration(config =>
        {
            // Added last, so these values win over appsettings*.json.
            var settings = new Dictionary<string, string?>
            {
                [ServerConstants.MigrateOnStartupKey] = migrateOnStartup.ToString(),
            };
            if (connectionString is not null)
            {
                settings[$"ConnectionStrings:{ServerConstants.ConnectionStringName}"] = connectionString;
            }

            config.AddInMemoryCollection(settings);
        });
    }
}
