using System.Net;
using System.Net.Http.Json;
using LlmObservability.Server.ApiKeys;
using LlmObservability.Server.Auth;
using LlmObservability.Server.Domain;
using LlmObservability.Server.Tests.Infrastructure;

namespace LlmObservability.Server.Tests.Auth;

/// <summary>End-to-end over HTTP: real server, real Postgres, the x-api-key header on a protected endpoint.</summary>
public sealed class ApiKeyAuthenticationTests(PostgresFixture postgres)
{
    private static readonly Uri ApiKeyInfoUrl = new("/api/v1/auth/api-key", UriKind.Relative);
    private static readonly DateTimeOffset T0 = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Request_without_api_key_gets_401()
    {
        var (connectionString, _) = await CreateDatabaseWithKeyAsync();
        await using var factory = new ServerFactory(connectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(ApiKeyInfoUrl, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("not-a-key")]
    [InlineData("llmobs_0123456789012345678901234567890123456789012")] // valid format, unknown key
    public async Task Request_with_malformed_or_unknown_api_key_gets_401(string apiKey)
    {
        var (connectionString, _) = await CreateDatabaseWithKeyAsync();
        await using var factory = new ServerFactory(connectionString);

        using var response = await GetWithKeyAsync(factory, apiKey);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Request_with_revoked_api_key_gets_401()
    {
        var (connectionString, created) = await CreateDatabaseWithKeyAsync();
        await using (var db = PostgresFixture.CreateContext(connectionString))
        {
            await new ApiKeyService(db, TimeProvider.System).RevokeAsync(created.ApiKey.Id, Ct);
        }

        await using var factory = new ServerFactory(connectionString);

        using var response = await GetWithKeyAsync(factory, created.PlainKey);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Request_with_valid_api_key_returns_its_project()
    {
        var (connectionString, created) = await CreateDatabaseWithKeyAsync();
        await using var factory = new ServerFactory(connectionString);

        using var response = await GetWithKeyAsync(factory, created.PlainKey);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiKeyInfoResponse>(Ct);
        Assert.NotNull(body);
        Assert.Equal(created.ApiKey.ProjectId, body.ProjectId);
        Assert.Equal(created.ApiKey.Id, body.ApiKeyId);
        Assert.Equal(created.ApiKey.KeyPrefix, body.KeyPrefix);
    }

    [Fact]
    public async Task LastUsedAt_is_written_on_first_use_then_at_most_once_per_interval()
    {
        var (connectionString, created) = await CreateDatabaseWithKeyAsync();
        var clock = new FixedTimeProvider(T0);
        await using var factory = new ServerFactory(connectionString, timeProvider: clock);

        // First use: written.
        (await GetWithKeyAsync(factory, created.PlainKey)).Dispose();
        Assert.Equal(T0.UtcDateTime, await ReadLastUsedAtAsync(connectionString, created.ApiKey.Id));

        // 30 seconds later: inside the interval, not written again.
        clock.Now = T0.AddSeconds(30);
        (await GetWithKeyAsync(factory, created.PlainKey)).Dispose();
        Assert.Equal(T0.UtcDateTime, await ReadLastUsedAtAsync(connectionString, created.ApiKey.Id));

        // After the interval: written again.
        var later = T0 + ApiKeyService.LastUsedUpdateInterval + TimeSpan.FromSeconds(1);
        clock.Now = later;
        (await GetWithKeyAsync(factory, created.PlainKey)).Dispose();
        Assert.Equal(later.UtcDateTime, await ReadLastUsedAtAsync(connectionString, created.ApiKey.Id));
    }

    private async Task<HttpResponseMessage> GetWithKeyAsync(ServerFactory factory, string apiKey)
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ServerConstants.ApiKeyHeader, apiKey);
        return await client.GetAsync(ApiKeyInfoUrl, Ct);
    }

    private async Task<(string ConnectionString, CreatedApiKey Created)> CreateDatabaseWithKeyAsync()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using var db = PostgresFixture.CreateContext(connectionString);
        var project = new Project { Name = "demo" };
        db.Projects.Add(project);
        await db.SaveChangesAsync(Ct);
        var created = await new ApiKeyService(db, TimeProvider.System).CreateAsync(project.Id, "backend", Ct);
        return (connectionString, created);
    }

    private async Task<DateTime?> ReadLastUsedAtAsync(string connectionString, Guid apiKeyId)
    {
        await using var db = PostgresFixture.CreateContext(connectionString);
        var apiKey = await db.ApiKeys.FindAsync([apiKeyId], Ct);
        return apiKey!.LastUsedAt;
    }
}
