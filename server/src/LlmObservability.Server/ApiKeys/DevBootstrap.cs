using LlmObservability.Server.Data;
using LlmObservability.Server.Domain;
using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.ApiKeys;

/// <summary>
/// Development convenience (ADR 0010): on an empty database, creates a "Default" project with one API key, so a
/// sample or SDK can send data before the key management UI exists. Off unless <c>Bootstrap:CreateDefaultProject</c>
/// is true (set in appsettings.Development.json only).
/// </summary>
internal static class DevBootstrap
{
    public const string DefaultProjectName = "Default";
    public const string KeyName = "Default (bootstrap)";

    /// <summary>
    /// Creates the default project and key if no project exists yet. Returns null when a project already exists,
    /// so the key is shown only once and never re-created on restart.
    /// </summary>
    public static async Task<CreatedApiKey?> CreateDefaultProjectAsync(AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        if (await db.Projects.AnyAsync(ct))
        {
            return null;
        }

        var project = new Project { Name = DefaultProjectName, CreatedAt = time.GetUtcNow().UtcDateTime };
        db.Projects.Add(project);
        await db.SaveChangesAsync(ct);

        return await new ApiKeyService(db, time).CreateAsync(project.Id, KeyName, ct);
    }

    /// <summary>Runs after the migration. The key goes to the console only: it must never reach log files.</summary>
    public static async Task RunIfEnabledAsync(WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>(ServerConstants.BootstrapDefaultProjectKey))
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var created = await CreateDefaultProjectAsync(db, app.Services.GetRequiredService<TimeProvider>(), app.Lifetime.ApplicationStopping);
        if (created is null)
        {
            return;
        }

        Console.WriteLine();
        Console.WriteLine($"Created project \"{DefaultProjectName}\" with an API key. It is shown only once:");
        Console.WriteLine($"  {created.PlainKey}");
        Console.WriteLine();
    }
}
