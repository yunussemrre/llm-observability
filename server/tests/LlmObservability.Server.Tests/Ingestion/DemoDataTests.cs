using System.Text.Json;
using LlmObservability.Server.Ingestion;

namespace LlmObservability.Server.Tests.Ingestion;

/// <summary>
/// samples/demo-data/demo-traces.json is sent to the real ingestion endpoint by hand (see CLAUDE.md) and used for
/// dashboard work and demos. These tests keep it valid when the ingestion contract changes.
/// </summary>
public sealed class DemoDataTests
{
    private static readonly Guid ProjectId = Guid.CreateVersion7();

    [Fact]
    public void Every_item_passes_the_ingestion_validator()
    {
        var items = LoadBatch();

        var failures = items
            .Select(item => IngestionValidator.Validate(item, ProjectId))
            .Where(result => result.Error is not null)
            .Select(result => $"{result.Id}: {result.Error}")
            .ToList();

        Assert.Empty(failures);
        Assert.True(items.Count > 0);
    }

    [Fact]
    public void Ids_are_unique_and_every_observation_belongs_to_a_trace_and_a_known_parent()
    {
        var items = LoadBatch();
        var ids = items.Select(i => i.GetProperty("id").GetGuid()).ToList();
        var traceIds = items.Where(i => i.GetProperty("type").GetString() == "trace").Select(i => i.GetProperty("id").GetGuid()).ToHashSet();
        var observations = items.Where(i => i.GetProperty("type").GetString() == "observation").ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.All(observations, o => Assert.Contains(o.GetProperty("traceId").GetGuid(), traceIds));

        var byId = observations.ToDictionary(o => o.GetProperty("id").GetGuid());
        foreach (var observation in observations.Where(o => o.TryGetProperty("parentObservationId", out _)))
        {
            var parent = byId[observation.GetProperty("parentObservationId").GetGuid()];
            Assert.Equal(observation.GetProperty("traceId").GetGuid(), parent.GetProperty("traceId").GetGuid());
        }
    }

    [Fact]
    public void Contains_the_cases_the_dashboard_needs_to_show()
    {
        var observations = LoadBatch().Where(i => i.GetProperty("type").GetString() == "observation").ToList();

        Assert.Contains(observations, o => o.GetProperty("status").GetString() == "error");
        Assert.Contains(observations, o => o.TryGetProperty("parentObservationId", out _));
        Assert.Contains(observations, o => o.GetProperty("observationType").GetString() == "event");
        Assert.Contains(observations, o => o.GetProperty("observationType").GetString() == "span");
    }

    private static List<JsonElement> LoadBatch()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "samples", "demo-data", "demo-traces.json")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory.FullName, "samples", "demo-data", "demo-traces.json")));
        return [.. document.RootElement.GetProperty("batch").EnumerateArray().Select(e => e.Clone())];
    }
}
