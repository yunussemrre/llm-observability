using LlmObservability.Server.Ingestion;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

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
    IReadOnlyDictionary<string, string?>? settings = null,
    bool runIngestionWorker = true)
    : WebApplicationFactory<Program>
{
    /// <summary>Admin credentials every test server starts with (override through <c>settings</c>).</summary>
    public const string AdminUsername = "admin";

    public const string AdminPassword = "test-password";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration(config =>
        {
            // Added last, so these values win over appsettings*.json.
            var values = new Dictionary<string, string?>
            {
                [ServerConstants.MigrateOnStartupKey] = migrateOnStartup.ToString(),
                [ServerConstants.BootstrapDefaultProjectKey] = "false", // ON in appsettings.Development.json
                ["Admin:Username"] = AdminUsername,
                ["Admin:Password"] = AdminPassword,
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

        builder.ConfigureTestServices(services =>
        {
            if (connectionString is null)
            {
                // The session cookie keys normally live in the database; without one, keep them in memory.
                services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
            }

            if (timeProvider is not null)
            {
                // Registered after the app's own services, so it replaces TimeProvider.System.
                services.AddSingleton(timeProvider);
            }

            if (!runIngestionWorker)
            {
                // Tests that inspect the queue directly must not race the background consumer.
                services.Remove(services.Single(d =>
                    d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(IngestionWorker)));
            }
        });
    }
}
