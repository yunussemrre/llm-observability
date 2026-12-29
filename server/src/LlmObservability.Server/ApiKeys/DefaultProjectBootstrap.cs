using LlmObservability.Server.Data;
using LlmObservability.Server.Domain;
using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.ApiKeys;

/// <summary>
/// First start on an empty database (ADR 0010): creates a "Default" project, so the dashboard has something to open and
/// Settings can create API keys. In development it can also create a key and print it once.
/// </summary>
internal static class DefaultProjectBootstrap
{
    public const string DefaultProjectName = "Default";
    public const string KeyName = "Default (bootstrap)";

    /// <summary>Creates the default project if no project exists yet. Returns null when one already exists.</summary>
    public static async Task<Project?> CreateProjectAsync(AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        if (await db.Projects.AnyAsync(ct))
        {
            return null;
        }

        var project = new Project { Name = DefaultProjectName, CreatedAt = time.GetUtcNow().UtcDateTime };
        db.Projects.Add(project);
        await db.SaveChangesAsync(ct);
        return project;
    }

    /// <summary>Runs after the migration, before the server listens.</summary>
    public static async Task RunIfEnabledAsync(WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>(ServerConstants.BootstrapDefaultProjectKey))
        {
            return;
        }

        var ct = app.Lifetime.ApplicationStopping;
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var project = await CreateProjectAsync(db, app.Services.GetRequiredService<TimeProvider>(), ct);
        if (project is null)
        {
            return;
        }

        if (!app.Configuration.GetValue<bool>(ServerConstants.BootstrapPrintApiKeyKey))
        {
            app.Logger.LogInformation("Created project \"{Project}\". Create an API key on the dashboard's Settings page.", project.Name);
            return;
        }

        var created = await scope.ServiceProvider.GetRequiredService<ApiKeyService>().CreateAsync(project.Id, KeyName, ct);

        // Console only, not the logger: the key must never reach log files.
        Console.WriteLine();
        Console.WriteLine($"Created project \"{project.Name}\" with an API key. It is shown only once:");
        Console.WriteLine($"  {created.PlainKey}");
        Console.WriteLine();
    }
}
