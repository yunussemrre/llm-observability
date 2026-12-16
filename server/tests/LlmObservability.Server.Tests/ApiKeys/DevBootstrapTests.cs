using LlmObservability.Server.ApiKeys;
using LlmObservability.Server.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.Tests.ApiKeys;

public sealed class DevBootstrapTests(PostgresFixture postgres)
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Empty_database_gets_a_default_project_and_a_working_key()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using var db = PostgresFixture.CreateContext(connectionString);

        var created = await DevBootstrap.CreateDefaultProjectAsync(db, TimeProvider.System, Ct);

        Assert.NotNull(created);
        var project = await db.Projects.SingleAsync(Ct);
        Assert.Equal(DevBootstrap.DefaultProjectName, project.Name);
        var found = await new ApiKeyService(db, TimeProvider.System).FindActiveAsync(created.PlainKey, Ct);
        Assert.Equal(project.Id, found?.ProjectId);
    }

    [Fact]
    public async Task Existing_project_is_left_alone_and_no_second_key_is_created()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using var db = PostgresFixture.CreateContext(connectionString);
        await DevBootstrap.CreateDefaultProjectAsync(db, TimeProvider.System, Ct);

        var second = await DevBootstrap.CreateDefaultProjectAsync(db, TimeProvider.System, Ct); // "restart"

        Assert.Null(second);
        Assert.Equal(1, await db.Projects.CountAsync(Ct));
        Assert.Equal(1, await db.ApiKeys.CountAsync(Ct));
    }

    [Fact]
    public async Task Startup_creates_nothing_unless_the_switch_is_on()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);

        await using (var factory = new ServerFactory(connectionString)) // switch off by default in tests
        {
            _ = factory.Server;
        }

        await using var db = PostgresFixture.CreateContext(connectionString);
        Assert.False(await db.Projects.AnyAsync(Ct));
    }
}
