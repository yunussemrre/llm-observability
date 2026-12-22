using System.Net;
using System.Net.Http.Json;
using LlmObservability.Server.Domain;
using LlmObservability.Server.Query;
using LlmObservability.Server.Tests.Infrastructure;

namespace LlmObservability.Server.Tests.Query;

/// <summary>GET /api/v1/traces: filters, validation and cursor pagination (roadmap #17).</summary>
public sealed class TraceListTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly DateTime T0 = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    private ServerFactory? _factory;
    private HttpClient? _client;
    private string _connectionString = "";
    private Guid _projectId;
    private Guid _otherProjectId;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync(Ct);
        await using var db = PostgresFixture.CreateContext(_connectionString);
        var project = new Project { Name = "demo" };
        var other = new Project { Name = "other" };
        db.Projects.AddRange(project, other);
        await db.SaveChangesAsync(Ct);
        (_projectId, _otherProjectId) = (project.Id, other.Id);

        _factory = new ServerFactory(_connectionString);
        _client = _factory.CreateClient();
        using var login = await _client.PostAsJsonAsync(
            new Uri("/api/v1/auth/login", UriKind.Relative),
            new { username = ServerFactory.AdminUsername, password = ServerFactory.AdminPassword },
            Ct);
        login.EnsureSuccessStatusCode();
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task Lists_newest_first_with_the_list_fields_and_only_the_projects_traces()
    {
        var older = await AddTraceAsync(name: "older", minutes: 0, userId: "u1", inputTokens: 10, outputTokens: 5, cost: 0.5m);
        var newer = await AddTraceAsync(name: "newer", minutes: 5);
        await AddTraceAsync(name: "foreign", minutes: 9, projectId: _otherProjectId);

        var page = await GetAsync();

        Assert.Equal([newer, older], page.Items.Select(i => i.Id));
        var item = page.Items[1];
        Assert.Equal("older", item.Name);
        Assert.Equal("u1", item.UserId);
        Assert.Equal(10, item.TotalInputTokens);
        Assert.Equal(5, item.TotalOutputTokens);
        Assert.Equal(0.5m, item.TotalCost);
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task From_is_inclusive_and_to_is_exclusive()
    {
        await AddTraceAsync(minutes: 0);
        var middle = await AddTraceAsync(minutes: 10);
        await AddTraceAsync(minutes: 20);

        var page = await GetAsync($"from={Iso(T0.AddMinutes(10))}&to={Iso(T0.AddMinutes(20))}");

        Assert.Equal([middle], page.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Model_filter_returns_traces_with_at_least_one_observation_of_that_model()
    {
        var withModel = await AddTraceAsync(minutes: 1);
        var otherModel = await AddTraceAsync(minutes: 2);
        await AddTraceAsync(minutes: 3); // no observations
        await AddObservationAsync(withModel, "gpt-4o-mini");
        await AddObservationAsync(withModel, "llama3.2");
        await AddObservationAsync(otherModel, "llama3.2");

        var page = await GetAsync("model=gpt-4o-mini");

        Assert.Equal([withModel], page.Items.Select(i => i.Id));
    }

    [Theory]
    [InlineData("error", "failed")]
    [InlineData("ERROR", "failed")]
    [InlineData("success", "fine")]
    public async Task Status_filter_uses_the_error_flag(string status, string expectedName)
    {
        await AddTraceAsync(name: "fine", minutes: 1);
        await AddTraceAsync(name: "failed", minutes: 2, hasError: true);

        var page = await GetAsync($"status={status}");

        Assert.Equal(expectedName, Assert.Single(page.Items).Name);
    }

    [Theory]
    [InlineData("SUPPORT", "support-reply")] // case-insensitive, name
    [InlineData("alice", "other")]           // user id
    [InlineData("sess-42", "third")]         // session id
    public async Task Search_matches_name_user_and_session_ignoring_case(string search, string expectedName)
    {
        await AddTraceAsync(name: "support-reply", minutes: 1);
        await AddTraceAsync(name: "other", minutes: 2, userId: "Alice");
        await AddTraceAsync(name: "third", minutes: 3, sessionId: "sess-42");

        var page = await GetAsync($"search={Uri.EscapeDataString(search)}");

        Assert.Equal(expectedName, Assert.Single(page.Items).Name);
    }

    [Fact]
    public async Task Search_treats_like_wildcards_as_plain_text()
    {
        await AddTraceAsync(name: "100% done", minutes: 1);
        await AddTraceAsync(name: "1000 done", minutes: 2);

        var page = await GetAsync($"search={Uri.EscapeDataString("100%")}");

        Assert.Equal("100% done", Assert.Single(page.Items).Name);
    }

    [Fact]
    public async Task Pages_follow_each_other_without_gaps_or_duplicates()
    {
        var ids = new List<Guid>();
        for (var i = 0; i < 7; i++)
        {
            ids.Add(await AddTraceAsync(minutes: i));
        }

        ids.Reverse(); // newest first
        var seen = new List<Guid>();
        string? cursor = null;
        var pages = 0;
        do
        {
            var page = await GetAsync("limit=3" + (cursor is null ? "" : $"&cursor={cursor}"));
            seen.AddRange(page.Items.Select(i => i.Id));
            cursor = page.NextCursor;
            pages++;
        }
        while (cursor is not null);

        Assert.Equal(3, pages);
        Assert.Equal(ids, seen);
    }

    [Fact]
    public async Task Traces_with_the_same_start_time_are_not_skipped_between_pages()
    {
        var ids = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            ids.Add(await AddTraceAsync(minutes: 0));
        }

        var first = await GetAsync("limit=2");
        var second = await GetAsync($"limit=2&cursor={first.NextCursor}");
        var third = await GetAsync($"limit=2&cursor={second.NextCursor}");

        var seen = first.Items.Concat(second.Items).Concat(third.Items).Select(i => i.Id).ToList();
        Assert.Equal(ids.Order(), seen.Order());
        Assert.Equal(5, seen.Distinct().Count());
        Assert.Null(third.NextCursor);
    }

    [Fact]
    public async Task Cursor_stays_stable_when_new_traces_arrive_between_requests()
    {
        for (var i = 0; i < 4; i++)
        {
            await AddTraceAsync(minutes: i);
        }

        var first = await GetAsync("limit=2");
        await AddTraceAsync(minutes: 100); // newer than everything: would shift an OFFSET page
        var second = await GetAsync($"limit=2&cursor={first.NextCursor}");

        Assert.Equal(2, second.Items.Count);
        Assert.Empty(first.Items.Select(i => i.Id).Intersect(second.Items.Select(i => i.Id)));
        Assert.All(second.Items, i => Assert.True(i.StartTime < first.Items[^1].StartTime));
        Assert.Null(second.NextCursor);
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=201")]
    [InlineData("status=maybe")]
    [InlineData("cursor=not-a-cursor")]
    [InlineData("from=2026-12-02T00:00:00Z&to=2026-12-01T00:00:00Z")]
    public async Task Invalid_parameters_return_400(string query)
    {
        using var response = await _client!.GetAsync(new Uri($"/api/v1/traces?projectId={_projectId}&{query}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Missing_project_id_returns_400()
    {
        using var response = await _client!.GetAsync(new Uri("/api/v1/traces", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Without_a_session_the_endpoint_returns_401()
    {
        using var anonymous = _factory!.CreateClient();

        using var response = await anonymous.GetAsync(new Uri($"/api/v1/traces?projectId={_projectId}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<TraceListResponse> GetAsync(string query = "")
    {
        var url = new Uri($"/api/v1/traces?projectId={_projectId}" + (query.Length > 0 ? "&" + query : ""), UriKind.Relative);
        var page = await _client!.GetFromJsonAsync<TraceListResponse>(url, Ct);
        return page!;
    }

    private static string Iso(DateTime value) => Uri.EscapeDataString(value.ToString("O", System.Globalization.CultureInfo.InvariantCulture));

    private async Task<Guid> AddTraceAsync(
        string? name = null,
        int minutes = 0,
        string? userId = null,
        string? sessionId = null,
        long inputTokens = 0,
        long outputTokens = 0,
        decimal cost = 0,
        bool hasError = false,
        Guid? projectId = null)
    {
        await using var db = PostgresFixture.CreateContext(_connectionString);
        var trace = new Trace
        {
            Id = Guid.CreateVersion7(),
            ProjectId = projectId ?? _projectId,
            Name = name ?? "t",
            StartTime = T0.AddMinutes(minutes),
            UserId = userId,
            SessionId = sessionId,
            TotalInputTokens = inputTokens,
            TotalOutputTokens = outputTokens,
            TotalCost = cost,
            HasError = hasError,
        };
        db.Traces.Add(trace);
        await db.SaveChangesAsync(Ct);
        return trace.Id;
    }

    private async Task AddObservationAsync(Guid traceId, string model)
    {
        await using var db = PostgresFixture.CreateContext(_connectionString);
        db.Observations.Add(new Observation
        {
            Id = Guid.CreateVersion7(),
            TraceId = traceId,
            ProjectId = _projectId,
            Type = ObservationType.Generation,
            StartTime = T0,
            Model = model,
        });
        await db.SaveChangesAsync(Ct);
    }
}
