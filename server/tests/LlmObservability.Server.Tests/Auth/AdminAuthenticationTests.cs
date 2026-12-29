using System.Net;
using System.Net.Http.Json;
using LlmObservability.Server.Auth;
using LlmObservability.Server.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace LlmObservability.Server.Tests.Auth;

/// <summary>Dashboard admin login with a session cookie (ADR 0005).</summary>
public sealed class AdminAuthenticationTests(PostgresFixture postgres)
{
    private static readonly Uri LoginUrl = new("/api/v1/auth/login", UriKind.Relative);
    private static readonly Uri LogoutUrl = new("/api/v1/auth/logout", UriKind.Relative);
    private static readonly Uri MeUrl = new("/api/v1/auth/me", UriKind.Relative);

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Correct_login_sets_a_safe_session_cookie_and_me_returns_the_admin()
    {
        await using var factory = new ServerFactory();
        using var client = factory.CreateClient();

        using var login = await LoginAsync(client, ServerFactory.AdminUsername, ServerFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{ServerConstants.AdminCookieName}=", cookie, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);

        var me = await client.GetFromJsonAsync<AdminInfoResponse>(MeUrl, Ct);
        Assert.Equal(ServerFactory.AdminUsername, me!.Username);
    }

    [Theory]
    [InlineData(ServerFactory.AdminUsername, "wrong-password")]
    [InlineData("someone-else", ServerFactory.AdminPassword)]
    public async Task Wrong_credentials_get_the_same_401_and_no_cookie(string username, string password)
    {
        await using var factory = new ServerFactory();
        using var client = factory.CreateClient();

        using var login = await LoginAsync(client, username, password);

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.False(login.Headers.Contains("Set-Cookie"));
        Assert.Contains("Invalid username or password.", await login.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_without_password_returns_400()
    {
        await using var factory = new ServerFactory();
        using var client = factory.CreateClient();

        using var login = await client.PostAsJsonAsync(LoginUrl, new { username = "admin" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
    }

    [Fact]
    public async Task Me_without_cookie_returns_401_instead_of_a_redirect()
    {
        await using var factory = new ServerFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var response = await client.GetAsync(MeUrl, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        await using var factory = new ServerFactory();
        using var client = factory.CreateClient();
        using var login = await LoginAsync(client, ServerFactory.AdminUsername, ServerFactory.AdminPassword);

        using var logout = await client.PostAsync(LogoutUrl, content: null, Ct);
        using var me = await client.GetAsync(MeUrl, Ct);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task Session_survives_a_server_restart()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);
        string cookie;
        await using (var first = new ServerFactory(connectionString))
        {
            using var client = first.CreateClient();
            using var login = await LoginAsync(client, ServerFactory.AdminUsername, ServerFactory.AdminPassword);
            cookie = Assert.Single(login.Headers.GetValues("Set-Cookie")).Split(';')[0];
        }

        await using var restarted = new ServerFactory(connectionString);
        using var sameBrowser = restarted.CreateClient();
        sameBrowser.DefaultRequestHeaders.Add("Cookie", cookie);
        using var me = await sameBrowser.GetAsync(MeUrl, Ct);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        // The keys must really come from the database, not from a folder both servers happen to share.
        await using var db = PostgresFixture.CreateContext(connectionString);
        Assert.NotEmpty(await db.DataProtectionKeys.ToListAsync(Ct));
    }

    [Fact]
    public async Task Too_many_login_attempts_return_429_with_retry_after()
    {
        await using var factory = new ServerFactory();
        using var client = factory.CreateClient();

        for (var i = 0; i < AdminAuthenticationDefaults.LoginAttemptsPerWindow; i++)
        {
            using var attempt = await LoginAsync(client, ServerFactory.AdminUsername, "wrong-password");
            Assert.Equal(HttpStatusCode.Unauthorized, attempt.StatusCode);
        }

        // Even the right password is refused until the window has passed.
        using var blocked = await LoginAsync(client, ServerFactory.AdminUsername, ServerFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.NotNull(blocked.Headers.RetryAfter?.Delta);
    }

    [Fact]
    public async Task Server_refuses_to_start_without_an_admin_password()
    {
        await using var factory = new ServerFactory(settings: new Dictionary<string, string?> { ["Admin:Password"] = "" });

        var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("Admin:Password is required", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cookie_and_api_key_are_not_interchangeable()
    {
        var (connectionString, apiKey) = await postgres.CreateDatabaseWithApiKeyAsync(Ct);
        await using var factory = new ServerFactory(connectionString);

        // An API key does not open dashboard endpoints...
        using (var sdkClient = factory.CreateClient())
        {
            sdkClient.DefaultRequestHeaders.Add(ServerConstants.ApiKeyHeader, apiKey.PlainKey);
            using var me = await sdkClient.GetAsync(MeUrl, Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        }

        // ...and an admin session does not open SDK endpoints.
        using var adminClient = factory.CreateClient();
        using var login = await LoginAsync(adminClient, ServerFactory.AdminUsername, ServerFactory.AdminPassword);
        using var ingest = await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/ingest", UriKind.Relative), new { batch = new[] { new { type = "trace" } } }, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, ingest.StatusCode);
    }

    private Task<HttpResponseMessage> LoginAsync(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync(LoginUrl, new { username, password }, Ct);
}
