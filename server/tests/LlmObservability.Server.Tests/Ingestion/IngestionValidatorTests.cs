using System.Text.Json;
using LlmObservability.Server.Domain;
using LlmObservability.Server.Ingestion;

namespace LlmObservability.Server.Tests.Ingestion;

public sealed class IngestionValidatorTests
{
    private static readonly Guid ProjectId = Guid.CreateVersion7();
    private const string TraceId = "019b0000-0000-7000-8000-000000000001";
    private const string ObservationId = "019b0000-0000-7000-8000-000000000002";

    [Fact]
    public void Valid_trace_is_mapped_with_project_from_caller_and_utc_times()
    {
        var result = Validate($$"""
            {
              "type": "trace", "id": "{{TraceId}}", "name": "support-reply",
              "startTime": "2026-12-09T12:00:00+03:00", "endTime": "2026-12-09T09:00:01.250Z",
              "userId": "u-42", "sessionId": "s-7", "tags": ["prod"], "metadata": { "region": "eu" },
              "projectId": "00000000-0000-0000-0000-000000000099"
            }
            """);

        var trace = Assert.IsType<TraceIngestionItem>(result.Item).Trace;
        Assert.Equal(Guid.Parse(TraceId), trace.Id);
        Assert.Equal(ProjectId, trace.ProjectId); // body "projectId" is ignored
        Assert.Equal(new DateTime(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc), trace.StartTime);
        Assert.Equal(DateTimeKind.Utc, trace.StartTime.Kind);
        Assert.Equal(1250, trace.DurationMs);
        Assert.Equal(["prod"], trace.Tags);
        Assert.Equal("""{ "region": "eu" }""", trace.Metadata);
    }

    [Fact]
    public void Valid_observation_is_mapped_with_tokens_status_and_raw_json()
    {
        var result = Validate($$"""
            {
              "type": "observation", "id": "{{ObservationId}}", "traceId": "{{TraceId}}",
              "observationType": "generation", "name": "chat",
              "startTime": "2026-12-09T09:00:00Z", "endTime": "2026-12-09T09:00:00.500Z",
              "provider": "openai", "model": "gpt-4o-mini",
              "input": [{ "role": "user", "content": "hi" }],
              "output": { "role": "assistant", "content": "hello" },
              "modelParameters": { "temperature": 0.2 },
              "usage": { "inputTokens": 120, "outputTokens": 340 },
              "status": "error", "errorMessage": "timeout"
            }
            """);

        var observation = Assert.IsType<ObservationIngestionItem>(result.Item).Observation;
        Assert.Equal(ProjectId, observation.ProjectId);
        Assert.Equal(Guid.Parse(TraceId), observation.TraceId);
        Assert.Equal(ObservationType.Generation, observation.Type);
        Assert.Equal(ObservationStatus.Error, observation.Status);
        Assert.Equal(120, observation.InputTokens);
        Assert.Equal(340, observation.OutputTokens);
        Assert.Equal(460, observation.TotalTokens);
        Assert.Equal(500, observation.DurationMs);
        Assert.Equal("""[{ "role": "user", "content": "hi" }]""", observation.Input);
        Assert.Null(observation.Cost); // calculated by the server when it is written
    }

    [Fact]
    public void Observation_without_status_or_usage_defaults_to_success_and_no_tokens()
    {
        var result = Validate($$"""
            { "type": "observation", "id": "{{ObservationId}}", "traceId": "{{TraceId}}",
              "observationType": "span", "startTime": "2026-12-09T09:00:00Z" }
            """);

        var observation = Assert.IsType<ObservationIngestionItem>(result.Item).Observation;
        Assert.Equal(ObservationStatus.Success, observation.Status);
        Assert.Null(observation.TotalTokens);
        Assert.Null(observation.EndTime);
        Assert.Null(observation.DurationMs);
    }

    [Theory]
    [InlineData("""[1, 2]""", "JSON object")]
    [InlineData("""{ "id": "x" }""", "'type' is required")]
    [InlineData("""{ "type": "span", "id": "x" }""", "Unknown type 'span'")]
    [InlineData("""{ "type": "trace", "startTime": "2026-12-09T09:00:00Z" }""", "'id' is required")]
    [InlineData("""{ "type": "trace", "id": "not-a-uuid", "startTime": "2026-12-09T09:00:00Z" }""", "Invalid value at '$.id'")]
    [InlineData("""{ "type": "trace", "id": "019b0000-0000-7000-8000-000000000001", "name": 123, "startTime": "2026-12-09T09:00:00Z" }""", "Invalid value at '$.name'")]
    [InlineData("""{ "type": "trace", "id": "019b0000-0000-7000-8000-000000000001" }""", "'startTime' is required")]
    [InlineData("""{ "type": "trace", "id": "019b0000-0000-7000-8000-000000000001", "startTime": "2026-12-09T09:00:00" }""", "'startTime' must be an ISO 8601 timestamp with an offset")]
    [InlineData("""{ "type": "trace", "id": "019b0000-0000-7000-8000-000000000001", "startTime": "2026-12-09T09:00:01Z", "endTime": "2026-12-09T09:00:00Z" }""", "'endTime' must not be before 'startTime'")]
    public void Invalid_items_are_rejected_with_a_reason(string json, string expectedReason)
    {
        var result = Validate(json);

        Assert.Null(result.Item);
        Assert.Contains(expectedReason, result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Observation_cost_sent_by_the_client_is_kept_as_an_override()
    {
        var result = Validate($$"""
            { "type": "observation", "id": "{{ObservationId}}", "traceId": "{{TraceId}}",
              "observationType": "generation", "startTime": "2026-12-09T09:00:00Z", "cost": 0.0123 }
            """);

        Assert.Equal(0.0123m, Assert.IsType<ObservationIngestionItem>(result.Item).Observation.Cost);
    }

    [Fact]
    public void Negative_observation_cost_is_rejected()
    {
        var result = Validate($$"""
            { "type": "observation", "id": "{{ObservationId}}", "traceId": "{{TraceId}}",
              "observationType": "generation", "startTime": "2026-12-09T09:00:00Z", "cost": -1 }
            """);

        Assert.Null(result.Item);
        Assert.Contains("'cost' must not be negative", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Observation_rules_are_checked()
    {
        var result = Validate($$"""
            { "type": "observation", "id": "{{ObservationId}}",
              "observationType": "llm", "status": "ok", "startTime": "2026-12-09T09:00:00Z",
              "usage": { "inputTokens": -1 } }
            """);

        Assert.Null(result.Item);
        Assert.Equal(ObservationId, result.Id);
        Assert.Contains("'traceId' is required", result.Error, StringComparison.Ordinal);
        Assert.Contains("'observationType' must be", result.Error, StringComparison.Ordinal);
        Assert.Contains("'status' must be", result.Error, StringComparison.Ordinal);
        Assert.Contains("must not be negative", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Length_and_tag_limits_are_enforced()
    {
        var longName = new string('n', IngestionLimits.MaxNameLength + 1);
        var tooManyTags = string.Join(",", Enumerable.Range(0, IngestionLimits.MaxTags + 1).Select(i => $"\"t{i}\""));

        var result = Validate($$"""
            { "type": "trace", "id": "{{TraceId}}", "startTime": "2026-12-09T09:00:00Z",
              "name": "{{longName}}", "tags": [{{tooManyTags}}] }
            """);

        Assert.Null(result.Item);
        Assert.Contains("'name' must be at most 200", result.Error, StringComparison.Ordinal);
        Assert.Contains("'tags' must have at most 50", result.Error, StringComparison.Ordinal);
    }

    private static ItemValidationResult Validate(string json)
    {
        using var document = JsonDocument.Parse(json);
        return IngestionValidator.Validate(document.RootElement, ProjectId);
    }
}
