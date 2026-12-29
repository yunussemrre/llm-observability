using LlmObservability.Server.ApiKeys;
using LlmObservability.Server.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.Tests.ApiKeys;

public sealed class DefaultProjectBootstrapTests(PostgresFixture postgres)
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Docker_settings_create_the_project_without_a_key()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);

        await StartServerAsync(connectionString, createProject: true, printApiKey: false);

        await using var db = PostgresFixture.CreateContext(connectionString);
        Assert.Equal(DefaultProjectBootstrap.DefaultProjectName, (await db.Projects.SingleAsync(Ct)).Name);
        Assert.False(await db.ApiKeys.AnyAsync(Ct));
    }

    [Fact]
    public async Task Development_settings_create_the_project_and_one_key_and_a_restart_adds_nothing()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);

        await StartServerAsync(connectionString, createProject: true, printApiKey: true);
        await StartServerAsync(connectionString, createProject: true, printApiKey: true);

        await using var db = PostgresFixture.CreateContext(connectionString);
        var project = await db.Projects.SingleAsync(Ct);
        var key = await db.ApiKeys.SingleAsync(Ct);
        Assert.Equal(project.Id, key.ProjectId);
        Assert.Equal(DefaultProjectBootstrap.KeyName, key.Name);
    }

    [Fact]
    public async Task Startup_creates_nothing_unless_the_switch_is_on()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);

        await StartServerAsync(connectionString, createProject: false, printApiKey: true);

        await using var db = PostgresFixture.CreateContext(connectionString);
        Assert.False(await db.Projects.AnyAsync(Ct));
        Assert.False(await db.ApiKeys.AnyAsync(Ct));
    }

    private static async Task StartServerAsync(string connectionString, bool createProject, bool printApiKey)
    {
        await using var factory = new ServerFactory(connectionString, settings: new Dictionary<string, string?>
        {
            [ServerConstants.BootstrapDefaultProjectKey] = createProject.ToString(),
            [ServerConstants.BootstrapPrintApiKeyKey] = printApiKey.ToString(),
        });
        _ = factory.Server;
    }
}
