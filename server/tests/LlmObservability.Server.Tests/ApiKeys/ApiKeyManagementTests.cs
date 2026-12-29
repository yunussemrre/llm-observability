using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LlmObservability.Server.ApiKeys;
using LlmObservability.Server.Domain;
using LlmObservability.Server.Tests.Infrastructure;

namespace LlmObservability.Server.Tests.ApiKeys;

/// <summary>/api/v1/projects/{id}/api-keys: the dashboard creates, lists and revokes keys (roadmap #26).</summary>
public sealed class ApiKeyManagementTests(PostgresFixture postgres) : IAsyncLifetime
{
    private ServerFactory? _factory;
    private HttpClient? _admin;
    private Guid _projectId;
    private Guid _otherProjectId;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using var db = PostgresFixture.CreateContext(connectionString);
        var project = new Project { Name = "demo" };
        var other = new Project { Name = "other" };
        db.Projects.AddRange(project, other);
        await db.SaveChangesAsync(Ct);
        (_projectId, _otherProjectId) = (project.Id, other.Id);

        _factory = new ServerFactory(connectionString);
        _admin = _factory.CreateClient();
        using var login = await _admin.PostAsJsonAsync(
            new Uri("/api/v1/auth/login", UriKind.Relative),
            new { username = ServerFactory.AdminUsername, password = ServerFactory.AdminPassword },
            Ct);
        login.EnsureSuccessStatusCode();
    }

    public async ValueTask DisposeAsync()
    {
        _admin?.Dispose();
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task A_created_key_is_returned_once_and_works_for_the_sdk_right_away()
    {
        var created = await CreateAsync(_projectId, "production backend");

        Assert.Equal("production backend", created.Name);
        Assert.StartsWith(created.KeyPrefix, created.Key, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, await PingAsync(created.Key));
    }

    [Fact]
    public async Task The_list_shows_keys_newest_first_without_the_secret()
    {
        var first = await CreateAsync(_projectId, "first");
        var second = await CreateAsync(_projectId, "second");
        await CreateAsync(_otherProjectId, "foreign");

        using var response = await _admin!.GetAsync(Url(_projectId), Ct);
        var body = await response.Content.ReadAsStringAsync(Ct);
        var items = JsonSerializer.Deserialize<List<ApiKeyListItem>>(body, JsonSerializerOptions.Web)!;

        Assert.Equal([second.Id, first.Id], items.Select(i => i.Id));
        Assert.DoesNotContain(first.Key, body, StringComparison.Ordinal);
        Assert.DoesNotContain("hash", body, StringComparison.OrdinalIgnoreCase);
        Assert.All(items, i => Assert.Null(i.RevokedAt));
    }

    [Fact]
    public async Task A_revoked_key_gets_401_and_stays_in_the_list_as_revoked()
    {
        var created = await CreateAsync(_projectId, "to revoke");

        using var revoke = await _admin!.DeleteAsync(Url(_projectId, created.Id), Ct);
        using var again = await _admin.DeleteAsync(Url(_projectId, created.Id), Ct);

        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode); // revoking twice is harmless
        Assert.Equal(HttpStatusCode.Unauthorized, await PingAsync(created.Key));
        var items = await _admin.GetFromJsonAsync<List<ApiKeyListItem>>(Url(_projectId), JsonSerializerOptions.Web, Ct);
        Assert.NotNull(items!.Single().RevokedAt);
    }

    [Fact]
    public async Task A_key_cannot_be_revoked_through_another_project()
    {
        var created = await CreateAsync(_projectId, "mine");

        using var response = await _admin!.DeleteAsync(Url(_otherProjectId, created.Id), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await PingAsync(created.Key));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_blank_name_is_rejected(string name)
    {
        using var response = await _admin!.PostAsJsonAsync(Url(_projectId), new { name }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_too_long_name_is_rejected()
    {
        using var response = await _admin!.PostAsJsonAsync(
            Url(_projectId), new { name = new string('x', ApiKeyManagementEndpoints.MaxNameLength + 1) }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_project_returns_404()
    {
        using var list = await _admin!.GetAsync(Url(Guid.NewGuid()), Ct);
        using var create = await _admin.PostAsJsonAsync(Url(Guid.NewGuid()), new { name = "x" }, Ct);

        Assert.Equal(HttpStatusCode.NotFound, list.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, create.StatusCode);
    }

    [Fact]
    public async Task Without_an_admin_session_every_endpoint_returns_401()
    {
        using var anonymous = _factory!.CreateClient();

        using var list = await anonymous.GetAsync(Url(_projectId), Ct);
        using var create = await anonymous.PostAsJsonAsync(Url(_projectId), new { name = "x" }, Ct);
        using var revoke = await anonymous.DeleteAsync(Url(_projectId, Guid.NewGuid()), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, revoke.StatusCode);
    }

    private static Uri Url(Guid projectId, Guid? keyId = null) =>
        new($"/api/v1/projects/{projectId}/api-keys" + (keyId is null ? "" : $"/{keyId}"), UriKind.Relative);

    private async Task<CreatedApiKeyResponse> CreateAsync(Guid projectId, string name)
    {
        using var response = await _admin!.PostAsJsonAsync(Url(projectId), new { name }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreatedApiKeyResponse>(JsonSerializerOptions.Web, Ct))!;
    }

    /// <summary>Calls the SDK-facing "who am I" endpoint with the key only (no admin cookie).</summary>
    private async Task<HttpStatusCode> PingAsync(string key)
    {
        using var sdk = _factory!.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/v1/auth/api-key", UriKind.Relative));
        request.Headers.Add("x-api-key", key);
        using var response = await sdk.SendAsync(request, Ct);
        return response.StatusCode;
    }
}
