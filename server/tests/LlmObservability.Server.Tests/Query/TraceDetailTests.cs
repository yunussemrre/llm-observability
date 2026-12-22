using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LlmObservability.Server.Domain;
using LlmObservability.Server.Tests.Infrastructure;

namespace LlmObservability.Server.Tests.Query;

/// <summary>GET /api/v1/traces/{id}: trace fields and the observation tree (roadmap #18).</summary>
public sealed class TraceDetailTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly DateTime T0 = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    private ServerFactory? _factory;
    private HttpClient? _client;
    private string _connectionString = "";
    private Guid _projectId;
    private Guid _otherProjectId;
    private Guid _traceId;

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

        _traceId = Guid.CreateVersion7();
        db.Traces.Add(new Trace
        {
            Id = _traceId,
            ProjectId = _projectId,
            Name = "support-reply",
            StartTime = T0,
            UserId = "u1",
            Tags = ["a", "b"],
            Metadata = """{"env":"test"}""",
            TotalInputTokens = 7,
            HasError = true,
        });
        await db.SaveChangesAsync(Ct);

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
    public async Task Returns_the_trace_fields_with_metadata_as_json()
    {
        using var body = await GetJsonAsync(_traceId);

        var root = body.RootElement;
        Assert.Equal("support-reply", root.GetProperty("name").GetString());
        Assert.Equal("u1", root.GetProperty("userId").GetString());
        Assert.Equal(2, root.GetProperty("tags").GetArrayLength());
        Assert.Equal("test", root.GetProperty("metadata").GetProperty("env").GetString()); // an object, not a string
        Assert.Equal(7, root.GetProperty("totalInputTokens").GetInt64());
        Assert.True(root.GetProperty("hasError").GetBoolean());
        Assert.Equal(0, root.GetProperty("observations").GetArrayLength());
    }

    [Fact]
    public async Task Nests_observations_by_parent_and_orders_siblings_by_start_time()
    {
        var root = await AddAsync(minutes: 0, name: "root", type: ObservationType.Span);
        var second = await AddAsync(minutes: 2, name: "second", parent: root);
        var first = await AddAsync(minutes: 1, name: "first", parent: root);
        var grandchild = await AddAsync(minutes: 3, name: "grandchild", parent: first);

        using var body = await GetJsonAsync(_traceId);

        var top = Assert.Single(body.RootElement.GetProperty("observations").EnumerateArray());
        Assert.Equal(root, top.GetProperty("id").GetGuid());
        Assert.Equal("span", top.GetProperty("type").GetString());
        var children = top.GetProperty("children").EnumerateArray().ToList();
        Assert.Equal([first, second], children.Select(c => c.GetProperty("id").GetGuid()));
        var nested = Assert.Single(children[0].GetProperty("children").EnumerateArray());
        Assert.Equal(grandchild, nested.GetProperty("id").GetGuid());
        Assert.Equal(0, children[1].GetProperty("children").GetArrayLength());
    }

    [Fact]
    public async Task Observation_returns_content_as_json_and_error_details()
    {
        await AddAsync(
            minutes: 0,
            name: "chat",
            model: "llama3.2",
            input: """[{"role":"user","contents":[{"text":"hi"}]}]""",
            parameters: """{"temperature":0.2}""",
            status: ObservationStatus.Error,
            error: "boom");

        using var body = await GetJsonAsync(_traceId);

        var observation = body.RootElement.GetProperty("observations")[0];
        Assert.Equal("generation", observation.GetProperty("type").GetString());
        Assert.Equal("error", observation.GetProperty("status").GetString());
        Assert.Equal("boom", observation.GetProperty("errorMessage").GetString());
        Assert.Equal("llama3.2", observation.GetProperty("model").GetString());
        Assert.Equal("hi", observation.GetProperty("input")[0].GetProperty("contents")[0].GetProperty("text").GetString());
        Assert.Equal(0.2, observation.GetProperty("modelParameters").GetProperty("temperature").GetDouble());
        Assert.Equal(JsonValueKind.Null, observation.GetProperty("output").ValueKind);
    }

    [Fact]
    public async Task Observation_with_an_unknown_parent_is_shown_at_the_top_level()
    {
        var known = await AddAsync(minutes: 0, name: "known");
        var orphan = await AddAsync(minutes: 1, name: "orphan", parent: Guid.CreateVersion7()); // parent not received (ADR 0008)

        using var body = await GetJsonAsync(_traceId);

        Assert.Equal(
            [known, orphan],
            body.RootElement.GetProperty("observations").EnumerateArray().Select(o => o.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task Parent_loops_do_not_hang_and_lose_no_observation()
    {
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        await AddAsync(minutes: 0, name: "a", id: a, parent: b);
        await AddAsync(minutes: 1, name: "b", id: b, parent: a);
        var self = await AddAsync(minutes: 2, name: "self", parent: null, selfParent: true);

        using var body = await GetJsonAsync(_traceId);

        var ids = new List<Guid>();
        Collect(body.RootElement.GetProperty("observations"), ids);
        Assert.Equal(3, ids.Count);
        Assert.Contains(self, ids);
    }

    [Fact]
    public async Task Unknown_trace_returns_404()
    {
        using var response = await _client!.GetAsync(Url(Guid.CreateVersion7()), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Trace_of_another_project_returns_404()
    {
        using var response = await _client!.GetAsync(
            new Uri($"/api/v1/traces/{_traceId}?projectId={_otherProjectId}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Missing_project_id_returns_400()
    {
        using var response = await _client!.GetAsync(new Uri($"/api/v1/traces/{_traceId}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Without_a_session_the_endpoint_returns_401()
    {
        using var anonymous = _factory!.CreateClient();

        using var response = await anonymous.GetAsync(Url(_traceId), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static void Collect(JsonElement nodes, List<Guid> ids)
    {
        foreach (var node in nodes.EnumerateArray())
        {
            ids.Add(node.GetProperty("id").GetGuid());
            Collect(node.GetProperty("children"), ids);
        }
    }

    private Uri Url(Guid id) => new($"/api/v1/traces/{id}?projectId={_projectId}", UriKind.Relative);

    private async Task<JsonDocument> GetJsonAsync(Guid id)
    {
        using var response = await _client!.GetAsync(Url(id), Ct);
        response.EnsureSuccessStatusCode();
        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(Ct), cancellationToken: Ct);
    }

    private async Task<Guid> AddAsync(
        int minutes,
        string name,
        Guid? parent = null,
        Guid? id = null,
        ObservationType type = ObservationType.Generation,
        string? model = null,
        string? input = null,
        string? parameters = null,
        ObservationStatus status = ObservationStatus.Success,
        string? error = null,
        bool selfParent = false)
    {
        var observationId = id ?? Guid.CreateVersion7();
        await using var db = PostgresFixture.CreateContext(_connectionString);
        db.Observations.Add(new Observation
        {
            Id = observationId,
            TraceId = _traceId,
            ProjectId = _projectId,
            ParentObservationId = selfParent ? observationId : parent,
            Type = type,
            Name = name,
            StartTime = T0.AddMinutes(minutes),
            Model = model,
            Input = input,
            ModelParameters = parameters,
            Status = status,
            ErrorMessage = error,
        });
        await db.SaveChangesAsync(Ct);
        return observationId;
    }
}
