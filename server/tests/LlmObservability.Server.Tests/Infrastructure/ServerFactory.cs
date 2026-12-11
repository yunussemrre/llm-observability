using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LlmObservability.Server.Tests.Infrastructure;

/// <summary>
/// Starts the real server in memory for a test, with explicit settings.
/// Defaults: no database and automatic migration OFF, so tests that don't need Postgres never touch it
/// (the test environment is "Development", where migration is otherwise ON).
/// </summary>
public sealed class ServerFactory(
    string? connectionString = null,
    bool migrateOnStartup = false,
    TimeProvider? timeProvider = null,
    IReadOnlyDictionary<string, string?>? settings = null)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration(config =>
        {
            // Added last, so these values win over appsettings*.json.
            var values = new Dictionary<string, string?>
            {
                [ServerConstants.MigrateOnStartupKey] = migrateOnStartup.ToString(),
            };
            if (connectionString is not null)
            {
                values[$"ConnectionStrings:{ServerConstants.ConnectionStringName}"] = connectionString;
            }

            foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
            {
                values[key] = value;
            }

            config.AddInMemoryCollection(values);
        });

        if (timeProvider is not null)
        {
            // Registered after the app's own services, so it replaces TimeProvider.System.
            builder.ConfigureTestServices(services => services.AddSingleton(timeProvider));
        }
    }
}
