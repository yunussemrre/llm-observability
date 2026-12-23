using System.Net;
using System.Net.Http.Json;
using LlmObservability.Server.Domain;
using LlmObservability.Server.Query;
using LlmObservability.Server.Tests.Infrastructure;

namespace LlmObservability.Server.Tests.Query;

/// <summary>GET /api/v1/projects: the dashboard's way to learn the project ids.</summary>
public sealed class ProjectListTests(PostgresFixture postgres)
{
    private static readonly Uri Url = new("/api/v1/projects", UriKind.Relative);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lists_the_projects_oldest_first()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using (var db = PostgresFixture.CreateContext(connectionString))
        {
            db.Projects.AddRange(
                new Project { Name = "second", CreatedAt = new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc) },
                new Project { Name = "first", CreatedAt = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc) });
            await db.SaveChangesAsync(Ct);
        }

        await using var factory = new ServerFactory(connectionString);
        using var client = await LoggedInClientAsync(factory);

        var projects = (await client.GetFromJsonAsync<List<ProjectListItem>>(Url, Ct))!;

        Assert.Equal(["first", "second"], projects.Select(p => p.Name));
        Assert.All(projects, p => Assert.NotEqual(Guid.Empty, p.Id));
    }

    [Fact]
    public async Task Without_a_session_the_endpoint_returns_401()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using var factory = new ServerFactory(connectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Url, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<HttpClient> LoggedInClientAsync(ServerFactory factory)
    {
        var client = factory.CreateClient();
        using var login = await client.PostAsJsonAsync(
            new Uri("/api/v1/auth/login", UriKind.Relative),
            new { username = ServerFactory.AdminUsername, password = ServerFactory.AdminPassword },
            Ct);
        login.EnsureSuccessStatusCode();
        return client;
    }
}
