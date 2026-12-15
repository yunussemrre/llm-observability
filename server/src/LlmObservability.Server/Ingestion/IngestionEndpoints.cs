using System.Security.Claims;
using System.Text.Json;
using LlmObservability.Server.Auth;

namespace LlmObservability.Server.Ingestion;

internal static class IngestionEndpoints
{
    public static IEndpointRouteBuilder MapIngestionEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/ingest", IngestAsync)
            .RequireAuthorization(ApiKeyAuthenticationDefaults.Policy)
            .WithTags("Ingestion")
            .WithSummary("Send a batch of traces and observations")
            .WithDescription(
                "Items are validated one by one: valid items are accepted, invalid ones are listed in `rejected` " +
                "and should not be resent. Accepted items are stored asynchronously; resending a batch is safe " +
                "(ids are client-generated and writes are idempotent).")
            // The handler reads the body itself, so the schema has to be declared here.
            .Accepts<IngestionRequestDto>("application/json")
            .Produces<IngestionResponse>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return app;
    }

    /// <summary>
    /// Validates the batch item by item, queues the valid ones and returns 202 right away (ADR 0003).
    /// The database write happens later in <see cref="IngestionWorker"/>.
    /// </summary>
    private static async Task<IResult> IngestAsync(
        HttpRequest request,
        ClaimsPrincipal user,
        IngestionQueue queue,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var body = await ReadBodyWithLimitAsync(request, ct);
        if (body is null)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status413PayloadTooLarge,
                detail: $"Request body must be at most {IngestionLimits.MaxRequestBodyBytes / (1024 * 1024)} MB.");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: "Request body is not valid JSON.");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("batch", out var batch)
                || batch.ValueKind != JsonValueKind.Array
                || batch.GetArrayLength() == 0)
            {
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: "'batch' must be a non-empty array.");
            }

            if (batch.GetArrayLength() > IngestionLimits.MaxBatchItems)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status413PayloadTooLarge,
                    detail: $"'batch' must have at most {IngestionLimits.MaxBatchItems} items.");
            }

            var projectId = user.GetProjectId();
            var accepted = new List<IngestionItem>();
            var rejected = new List<RejectedItem>();
            var index = 0;
            foreach (var element in batch.EnumerateArray())
            {
                var result = IngestionValidator.Validate(element, projectId);
                if (result.Item is not null)
                {
                    accepted.Add(result.Item);
                }
                else
                {
                    rejected.Add(new RejectedItem(index, result.Id, result.Error!));
                }

                index++;
            }

            if (accepted.Count > 0 && !queue.TryEnqueue(accepted))
            {
                loggerFactory.CreateLogger(typeof(IngestionEndpoints)).LogWarning(
                    "Ingestion queue is full; rejected a batch of {Count} items with 503.", accepted.Count);
                request.HttpContext.Response.Headers.RetryAfter = IngestionLimits.RetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, detail: "Ingestion queue is full. Retry later.");
            }

            return Results.Accepted(uri: null, new IngestionResponse(accepted.Count, rejected));
        }
    }

    /// <summary>
    /// Reads the body, but never more than the limit (works for chunked uploads without Content-Length too).
    /// Returns null when the body is too large.
    /// </summary>
    private static async Task<byte[]?> ReadBodyWithLimitAsync(HttpRequest request, CancellationToken ct)
    {
        if (request.ContentLength > IngestionLimits.MaxRequestBodyBytes)
        {
            return null; // rejected without reading anything
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[81_920];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > IngestionLimits.MaxRequestBodyBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
