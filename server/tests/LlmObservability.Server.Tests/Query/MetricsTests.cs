using System.Net;
using System.Net.Http.Json;
using LlmObservability.Server.Domain;
using LlmObservability.Server.Query;
using LlmObservability.Server.Tests.Infrastructure;

namespace LlmObservability.Server.Tests.Query;

/// <summary>GET /api/v1/metrics/*: numbers against a small, known data set (roadmap #24).</summary>
public sealed class MetricsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly DateTime Day1 = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Day2 = Day1.AddDays(1);

    // Starts at the real time so the login cookie is valid for the HTTP client; moved to the test date after login.
    private readonly FixedTimeProvider _clock = new(DateTimeOffset.UtcNow);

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

        // Four traces: durations 1000/2000/3000/4000 ms (avg 2500, p95 3850), one failed.
        var trace1 = await AddTraceAsync(Day1, durationMs: 1000, input: 10, output: 1, cost: 0.1m, userId: "alice");
        await AddTraceAsync(Day1.AddHours(1), durationMs: 2000, input: 20, output: 2, cost: 0.2m, hasError: true, userId: "alice");
        var trace3 = await AddTraceAsync(Day2, durationMs: 3000, input: 30, output: 3, cost: 0.3m);
        await AddTraceAsync(Day2.AddHours(1), durationMs: 4000, input: 40, output: 4, cost: 0.4m, userId: "bob");
        var foreign = await AddTraceAsync(Day1, durationMs: 9999, input: 999, output: 999, cost: 9m, projectId: _otherProjectId);

        // Generations: mini x3 (one failed), 4o x1. A span and a foreign generation must be ignored.
        await AddObservationAsync(trace1, Day1, "gpt-4o-mini", 10, 5, 0.1m, 100);
        await AddObservationAsync(trace1, Day1.AddMinutes(5), "gpt-4o-mini", 20, 10, 0.2m, 300, failed: true);
        await AddObservationAsync(trace1, Day1.AddMinutes(10), "gpt-4o", 100, 50, 1.0m, 500);
        await AddObservationAsync(trace3, Day2, "gpt-4o-mini", 30, 15, 0.3m, 200);
        await AddObservationAsync(trace1, Day1, null, 1, 1, 7m, 1, type: ObservationType.Span);
        await AddObservationAsync(foreign, Day1, "gpt-4o", 1, 1, 7m, 1, projectId: _otherProjectId);

        _factory = new ServerFactory(_connectionString, timeProvider: _clock);
        _client = _factory.CreateClient();
        using var login = await _client.PostAsJsonAsync(
            new Uri("/api/v1/auth/login", UriKind.Relative),
            new { username = ServerFactory.AdminUsername, password = ServerFactory.AdminPassword },
            Ct);
        login.EnsureSuccessStatusCode();
        _clock.Now = new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero); // "now" for the default range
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
    public async Task Overview_sums_the_project_and_calculates_error_rate_and_latency()
    {
        var overview = await GetAsync<MetricsOverview>("overview");

        Assert.Equal(4, overview.TraceCount);
        Assert.Equal(1, overview.ErrorTraceCount);
        Assert.Equal(0.25, overview.ErrorRate);
        Assert.Equal(4, overview.GenerationCount);
        Assert.Equal(100, overview.InputTokens);
        Assert.Equal(10, overview.OutputTokens);
        Assert.Equal(1.0m, overview.Cost);
        Assert.Equal(2500, overview.AvgLatencyMs);
        Assert.Equal(3850, overview.P95LatencyMs!.Value, 3);
    }

    [Fact]
    public async Task Overview_respects_the_time_range()
    {
        var overview = await GetAsync<MetricsOverview>("overview", "from=2026-12-02T00:00:00Z");

        Assert.Equal(2, overview.TraceCount);
        Assert.Equal(0, overview.ErrorTraceCount);
        Assert.Equal(1, overview.GenerationCount);
        Assert.Equal(0.7m, overview.Cost);
        Assert.Equal(3500, overview.AvgLatencyMs);
    }

    [Fact]
    public async Task Overview_of_an_empty_range_is_zero_with_no_latency()
    {
        var overview = await GetAsync<MetricsOverview>("overview", "from=2027-01-01T00:00:00Z&to=2027-02-01T00:00:00Z");

        Assert.Equal(0, overview.TraceCount);
        Assert.Equal(0, overview.ErrorRate);
        Assert.Equal(0m, overview.Cost);
        Assert.Null(overview.AvgLatencyMs);
        Assert.Null(overview.P95LatencyMs);
    }

    [Fact]
    public async Task Timeseries_groups_generations_by_utc_day_and_model()
    {
        var points = await GetAsync<List<TimeseriesPoint>>("timeseries");

        Assert.Equal(3, points.Count);

        Assert.Equal((new DateOnly(2026, 12, 1), "gpt-4o"), (points[0].Day, points[0].Model));
        Assert.Equal(1, points[0].Calls);
        Assert.Equal(1.0m, points[0].Cost);

        Assert.Equal((new DateOnly(2026, 12, 1), "gpt-4o-mini"), (points[1].Day, points[1].Model));
        Assert.Equal(2, points[1].Calls);
        Assert.Equal(1, points[1].ErrorCalls);
        Assert.Equal(30, points[1].InputTokens);
        Assert.Equal(15, points[1].OutputTokens);
        Assert.Equal(0.3m, points[1].Cost);

        Assert.Equal((new DateOnly(2026, 12, 2), "gpt-4o-mini"), (points[2].Day, points[2].Model));
        Assert.Equal(1, points[2].Calls);
    }

    [Fact]
    public async Task Models_breakdown_is_ordered_by_cost_with_latency_percentiles()
    {
        var models = await GetAsync<List<ModelUsage>>("models");

        Assert.Equal(["gpt-4o", "gpt-4o-mini"], models.Select(m => m.Model));

        var mini = models[1];
        Assert.Equal(3, mini.Calls);
        Assert.Equal(1, mini.ErrorCalls);
        Assert.Equal(60, mini.InputTokens);
        Assert.Equal(30, mini.OutputTokens);
        Assert.Equal(0.6m, mini.Cost);
        Assert.Equal(200, mini.AvgLatencyMs);
        Assert.Equal(290, mini.P95LatencyMs!.Value, 3);
        Assert.Equal(500, models[0].P95LatencyMs);
    }

    [Fact]
    public async Task Top_traces_are_the_most_expensive_first_and_respect_limit_and_range()
    {
        var top = await GetAsync<List<TraceListItem>>("top-traces");
        var limited = await GetAsync<List<TraceListItem>>("top-traces", "limit=2");
        var day2Only = await GetAsync<List<TraceListItem>>("top-traces", "from=2026-12-02T00:00:00Z");

        Assert.Equal([0.4m, 0.3m, 0.2m, 0.1m], top.Select(t => t.TotalCost)); // the foreign 9.0 trace is not listed
        Assert.Equal([0.4m, 0.3m], limited.Select(t => t.TotalCost));
        Assert.Equal([0.4m, 0.3m], day2Only.Select(t => t.TotalCost));
    }

    [Fact]
    public async Task Users_are_grouped_by_user_id_most_expensive_first_and_traces_without_user_form_one_group()
    {
        var users = await GetAsync<List<UserUsage>>("users");

        // bob 0.4; alice and the traces without a user both 0.3, alice has more traces.
        Assert.Equal(["bob", "alice", null], users.Select(u => u.UserId));

        var alice = users[1];
        Assert.Equal(2, alice.TraceCount);
        Assert.Equal(1, alice.ErrorTraceCount);
        Assert.Equal(30, alice.InputTokens);
        Assert.Equal(3, alice.OutputTokens);
        Assert.Equal(0.3m, alice.Cost);
        Assert.Equal(Day1.AddHours(1), alice.LastSeen);
        Assert.Equal(0.3m, users[2].Cost);
    }

    [Fact]
    public async Task Users_respect_the_time_range_and_ignore_other_projects()
    {
        var users = await GetAsync<List<UserUsage>>("users", "from=2026-12-02T00:00:00Z");

        Assert.Equal(["bob", null], users.Select(u => u.UserId));
        Assert.Equal(2, users.Sum(u => u.TraceCount));
    }

    [Fact]
    public async Task Top_traces_limit_out_of_range_returns_400()
    {
        using var response = await _client!.GetAsync(
            new Uri($"/api/v1/metrics/top-traces?projectId={_projectId}&limit=0", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("overview")]
    [InlineData("timeseries")]
    [InlineData("models")]
    [InlineData("top-traces")]
    [InlineData("users")]
    public async Task Invalid_range_returns_400_and_missing_project_returns_400(string endpoint)
    {
        using var reversed = await _client!.GetAsync(
            new Uri($"/api/v1/metrics/{endpoint}?projectId={_projectId}&from=2026-12-02T00:00:00Z&to=2026-12-01T00:00:00Z", UriKind.Relative), Ct);
        using var noProject = await _client.GetAsync(new Uri($"/api/v1/metrics/{endpoint}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, reversed.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noProject.StatusCode);
    }

    [Fact]
    public async Task Without_a_session_the_endpoints_return_401()
    {
        using var anonymous = _factory!.CreateClient();

        using var response = await anonymous.GetAsync(
            new Uri($"/api/v1/metrics/overview?projectId={_projectId}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<T> GetAsync<T>(string endpoint, string query = "")
    {
        var url = new Uri($"/api/v1/metrics/{endpoint}?projectId={_projectId}" + (query.Length > 0 ? "&" + query : ""), UriKind.Relative);
        return (await _client!.GetFromJsonAsync<T>(url, Ct))!;
    }

    private async Task<Guid> AddTraceAsync(
        DateTime start, long durationMs, long input, long output, decimal cost, bool hasError = false, Guid? projectId = null, string? userId = null)
    {
        await using var db = PostgresFixture.CreateContext(_connectionString);
        var trace = new Trace
        {
            UserId = userId,
            Id = Guid.CreateVersion7(),
            ProjectId = projectId ?? _projectId,
            StartTime = start,
            EndTime = start.AddMilliseconds(durationMs),
            DurationMs = durationMs,
            TotalInputTokens = input,
            TotalOutputTokens = output,
            TotalCost = cost,
            HasError = hasError,
        };
        db.Traces.Add(trace);
        await db.SaveChangesAsync(Ct);
        return trace.Id;
    }

    private async Task AddObservationAsync(
        Guid traceId,
        DateTime start,
        string? model,
        long input,
        long output,
        decimal cost,
        long durationMs,
        bool failed = false,
        ObservationType type = ObservationType.Generation,
        Guid? projectId = null)
    {
        await using var db = PostgresFixture.CreateContext(_connectionString);
        db.Observations.Add(new Observation
        {
            Id = Guid.CreateVersion7(),
            TraceId = traceId,
            ProjectId = projectId ?? _projectId,
            Type = type,
            StartTime = start,
            DurationMs = durationMs,
            Model = model,
            InputTokens = input,
            OutputTokens = output,
            Cost = cost,
            Status = failed ? ObservationStatus.Error : ObservationStatus.Success,
        });
        await db.SaveChangesAsync(Ct);
    }
}
