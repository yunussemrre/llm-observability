using System.Net;
using System.Text.Json;
using LlmObservability.Server.Tests.Infrastructure;

namespace LlmObservability.Server.Tests.OpenApi;

/// <summary>The OpenAPI document and the Scalar UI. No database needed.</summary>
public sealed class ApiDocumentationTests
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Document_describes_the_ingest_endpoint_with_its_request_and_responses()
    {
        using var document = await GetDocumentAsync();
        var ingest = document.RootElement.GetProperty("paths").GetProperty("/api/v1/ingest").GetProperty("post");

        Assert.True(ingest.GetProperty("requestBody").GetProperty("content").TryGetProperty("application/json", out _));
        var responses = ingest.GetProperty("responses");
        foreach (var status in new[] { "202", "400", "401", "413", "503" })
        {
            Assert.True(responses.TryGetProperty(status, out _), $"Missing response {status}.");
        }
    }

    [Fact]
    public async Task Batch_items_are_a_trace_or_observation_union_keyed_by_type()
    {
        using var document = await GetDocumentAsync();
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");

        var union = schemas.EnumerateObject().Single(s =>
            s.Value.TryGetProperty("discriminator", out var discriminator)
            && discriminator.GetProperty("propertyName").GetString() == "type");

        // ASP.NET Core writes polymorphic types as anyOf + discriminator.
        Assert.Equal(2, union.Value.GetProperty("anyOf").GetArrayLength());
        var mapping = union.Value.GetProperty("discriminator").GetProperty("mapping");
        Assert.True(mapping.TryGetProperty("trace", out _));
        Assert.True(mapping.TryGetProperty("observation", out _));
    }

    [Fact]
    public async Task Api_key_scheme_is_declared_and_required_only_on_api_key_endpoints()
    {
        using var document = await GetDocumentAsync();
        var root = document.RootElement;

        var scheme = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("ApiKey");
        Assert.Equal("apiKey", scheme.GetProperty("type").GetString());
        Assert.Equal("header", scheme.GetProperty("in").GetString());
        Assert.Equal(ServerConstants.ApiKeyHeader, scheme.GetProperty("name").GetString());

        var paths = root.GetProperty("paths");
        Assert.True(RequiresApiKey(paths.GetProperty("/api/v1/ingest").GetProperty("post")));
        Assert.True(RequiresApiKey(paths.GetProperty("/api/v1/auth/api-key").GetProperty("get")));
        Assert.False(RequiresApiKey(paths.GetProperty("/health").GetProperty("get")));
    }

    [Fact]
    public async Task Admin_cookie_scheme_is_declared_and_required_on_me()
    {
        using var document = await GetDocumentAsync();
        var root = document.RootElement;

        var scheme = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("AdminCookie");
        Assert.Equal("cookie", scheme.GetProperty("in").GetString());
        Assert.Equal(ServerConstants.AdminCookieName, scheme.GetProperty("name").GetString());

        var me = root.GetProperty("paths").GetProperty("/api/v1/auth/me").GetProperty("get");
        Assert.Contains(me.GetProperty("security").EnumerateArray(), r => r.TryGetProperty("AdminCookie", out _));
    }

    [Fact]
    public async Task Scalar_ui_is_served()
    {
        await using var factory = new ServerFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/scalar", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    private static bool RequiresApiKey(JsonElement operation) =>
        operation.TryGetProperty("security", out var security)
        && security.EnumerateArray().Any(requirement => requirement.TryGetProperty("ApiKey", out _));

    private async Task<JsonDocument> GetDocumentAsync()
    {
        await using var factory = new ServerFactory();
        using var client = factory.CreateClient();
        await using var stream = await client.GetStreamAsync(new Uri("/openapi/v1.json", UriKind.Relative), Ct);
        return await JsonDocument.ParseAsync(stream, cancellationToken: Ct);
    }
}
