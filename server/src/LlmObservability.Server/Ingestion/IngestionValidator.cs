using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using LlmObservability.Server.Domain;

namespace LlmObservability.Server.Ingestion;

/// <summary>
/// Validates ONE batch item and maps it to an entity. Pure code (no HTTP, no database), so it's easy to unit test.
/// Each item is parsed on its own, so one bad item rejects only itself (partial success).
/// </summary>
internal static partial class IngestionValidator
{
    /// <summary>Ends with "Z" or a numeric offset such as "+03:00" / "-0500".</summary>
    [GeneratedRegex(@"(Z|[+-]\d{2}:?\d{2})$", RegexOptions.IgnoreCase)]
    private static partial Regex ExplicitOffset();

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static ItemValidationResult Validate(JsonElement item, Guid projectId)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return ItemValidationResult.Fail(null, "Item must be a JSON object.");
        }

        var id = item.TryGetProperty("id", out var idElement) && idElement.ValueKind == JsonValueKind.String
            ? idElement.GetString()
            : null;

        if (!item.TryGetProperty("type", out var typeElement) || typeElement.ValueKind != JsonValueKind.String)
        {
            return ItemValidationResult.Fail(id, "'type' is required ('trace' or 'observation').");
        }

        try
        {
            return typeElement.GetString() switch
            {
                "trace" => ValidateTrace(item.Deserialize<TraceItemDto>(JsonOptions)!, projectId, id),
                "observation" => ValidateObservation(item.Deserialize<ObservationItemDto>(JsonOptions)!, projectId, id),
                var other => ItemValidationResult.Fail(id, $"Unknown type '{other}' (expected 'trace' or 'observation')."),
            };
        }
        catch (JsonException ex)
        {
            // Wrong JSON type for a field, e.g. "id": "not-a-uuid" or "name": 123.
            return ItemValidationResult.Fail(id, $"Invalid value at '{ex.Path}'.");
        }
    }

    private static ItemValidationResult ValidateTrace(TraceItemDto dto, Guid projectId, string? id)
    {
        var errors = new List<string>();

        RequireId(dto.Id, "id", errors);
        var (start, end) = ValidateTimes(dto.StartTime, dto.EndTime, errors);
        MaxLength(dto.Name, IngestionLimits.MaxNameLength, "name", errors);
        MaxLength(dto.UserId, IngestionLimits.MaxUserOrSessionIdLength, "userId", errors);
        MaxLength(dto.SessionId, IngestionLimits.MaxUserOrSessionIdLength, "sessionId", errors);
        ValidateTags(dto.Tags, errors);

        if (errors.Count > 0)
        {
            return ItemValidationResult.Fail(id, string.Join(" ", errors));
        }

        return ItemValidationResult.Ok(id, new TraceIngestionItem(new Trace
        {
            Id = dto.Id!.Value,
            ProjectId = projectId, // always from the API key, never from the request body
            Name = dto.Name,
            StartTime = start!.Value,
            EndTime = end,
            DurationMs = DurationMs(start, end),
            UserId = dto.UserId,
            SessionId = dto.SessionId,
            Tags = dto.Tags ?? [],
            Metadata = RawJson(dto.Metadata),
        }));
    }

    private static ItemValidationResult ValidateObservation(ObservationItemDto dto, Guid projectId, string? id)
    {
        var errors = new List<string>();

        RequireId(dto.Id, "id", errors);
        RequireId(dto.TraceId, "traceId", errors);
        var (start, end) = ValidateTimes(dto.StartTime, dto.EndTime, errors);
        var type = ParseObservationType(dto.ObservationType, errors);
        var status = ParseStatus(dto.Status, errors);
        MaxLength(dto.Name, IngestionLimits.MaxNameLength, "name", errors);
        MaxLength(dto.Provider, IngestionLimits.MaxProviderLength, "provider", errors);
        MaxLength(dto.Model, IngestionLimits.MaxModelLength, "model", errors);
        MaxLength(dto.ErrorMessage, IngestionLimits.MaxErrorMessageLength, "errorMessage", errors);
        if (dto.Usage?.InputTokens < 0 || dto.Usage?.OutputTokens < 0)
        {
            errors.Add("'usage' token counts must not be negative.");
        }

        if (dto.Cost < 0)
        {
            errors.Add("'cost' must not be negative.");
        }

        if (errors.Count > 0)
        {
            return ItemValidationResult.Fail(id, string.Join(" ", errors));
        }

        var inputTokens = dto.Usage?.InputTokens;
        var outputTokens = dto.Usage?.OutputTokens;

        return ItemValidationResult.Ok(id, new ObservationIngestionItem(new Observation
        {
            Id = dto.Id!.Value,
            TraceId = dto.TraceId!.Value,
            ProjectId = projectId, // always from the API key, never from the request body
            ParentObservationId = dto.ParentObservationId,
            Type = type!.Value,
            Name = dto.Name,
            StartTime = start!.Value,
            EndTime = end,
            DurationMs = DurationMs(start, end),
            Provider = dto.Provider,
            Model = dto.Model,
            Input = RawJson(dto.Input),
            Output = RawJson(dto.Output),
            ModelParameters = RawJson(dto.ModelParameters),
            InputTokens = inputTokens,
            OutputTokens = outputTokens,
            TotalTokens = inputTokens is null && outputTokens is null ? null : (inputTokens ?? 0) + (outputTokens ?? 0),
            Cost = dto.Cost,
            Status = status!.Value,
            ErrorMessage = dto.ErrorMessage,
            Metadata = RawJson(dto.Metadata),
        }));
    }

    private static void RequireId(Guid? value, string field, List<string> errors)
    {
        if (value is null || value == Guid.Empty)
        {
            errors.Add($"'{field}' is required and must be a UUID.");
        }
    }

    private static (DateTime? Start, DateTime? End) ValidateTimes(string? startText, string? endText, List<string> errors)
    {
        DateTime? start = null;
        DateTime? end = null;

        if (startText is null)
        {
            errors.Add("'startTime' is required.");
        }
        else if (TryParseUtc(startText, out var parsedStart))
        {
            start = parsedStart;
        }
        else
        {
            errors.Add("'startTime' must be an ISO 8601 timestamp with an offset, e.g. 2026-12-09T09:00:00Z.");
        }

        if (endText is not null)
        {
            if (TryParseUtc(endText, out var parsedEnd))
            {
                end = parsedEnd;
            }
            else
            {
                errors.Add("'endTime' must be an ISO 8601 timestamp with an offset, e.g. 2026-12-09T09:00:01Z.");
            }
        }

        if (start is not null && end is not null && end < start)
        {
            errors.Add("'endTime' must not be before 'startTime'.");
        }

        return (start, end);
    }

    /// <summary>
    /// Requires an explicit offset ("Z" or "+03:00"). A time without one is ambiguous (whose local time?),
    /// so we reject it instead of guessing.
    /// </summary>
    private static bool TryParseUtc(string text, out DateTime utc)
    {
        utc = default;
        if (!ExplicitOffset().IsMatch(text)
            || !DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
        {
            return false;
        }

        utc = value.UtcDateTime;
        return true;
    }

    private static ObservationType? ParseObservationType(string? value, List<string> errors)
    {
        switch (value)
        {
            case "generation":
                return ObservationType.Generation;
            case "span":
                return ObservationType.Span;
            case "event":
                return ObservationType.Event;
            default:
                errors.Add("'observationType' must be 'generation', 'span' or 'event'.");
                return null;
        }
    }

    private static ObservationStatus? ParseStatus(string? value, List<string> errors)
    {
        switch (value)
        {
            case null or "success":
                return ObservationStatus.Success;
            case "error":
                return ObservationStatus.Error;
            default:
                errors.Add("'status' must be 'success' or 'error'.");
                return null;
        }
    }

    private static void MaxLength(string? value, int max, string field, List<string> errors)
    {
        if (value?.Length > max)
        {
            errors.Add($"'{field}' must be at most {max} characters.");
        }
    }

    private static void ValidateTags(string[]? tags, List<string> errors)
    {
        if (tags is null)
        {
            return;
        }

        if (tags.Length > IngestionLimits.MaxTags)
        {
            errors.Add($"'tags' must have at most {IngestionLimits.MaxTags} entries.");
        }

        if (tags.Any(t => string.IsNullOrEmpty(t) || t.Length > IngestionLimits.MaxTagLength))
        {
            errors.Add($"Each tag must be 1 to {IngestionLimits.MaxTagLength} characters.");
        }
    }

    private static long? DurationMs(DateTime? start, DateTime? end) =>
        start is not null && end is not null ? (long)Math.Round((end.Value - start.Value).TotalMilliseconds) : null;

    /// <summary>Keeps free-form JSON exactly as sent; stored in a jsonb column.</summary>
    private static string? RawJson(JsonElement? element) =>
        element is { ValueKind: not JsonValueKind.Null and not JsonValueKind.Undefined } value ? value.GetRawText() : null;
}

/// <summary>Either a validated item or a reason. <see cref="Id"/> is the raw id from the request, if any.</summary>
internal sealed record ItemValidationResult(string? Id, IngestionItem? Item, string? Error)
{
    public static ItemValidationResult Ok(string? id, IngestionItem item) => new(id, item, null);

    public static ItemValidationResult Fail(string? id, string error) => new(id, null, error);
}
