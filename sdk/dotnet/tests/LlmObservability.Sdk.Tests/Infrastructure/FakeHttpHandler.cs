using System.Collections.Concurrent;
using System.Net;

namespace LlmObservability.Sdk.Tests.Infrastructure;

/// <summary>Stands in for the server: records every request and answers with the test's responder.</summary>
internal sealed class FakeHttpHandler(Func<RecordedRequest, HttpResponseMessage>? respond = null) : HttpMessageHandler
{
    private readonly ConcurrentQueue<RecordedRequest> _requests = new();

    public IReadOnlyList<RecordedRequest> Requests => [.. _requests];

    public static HttpResponseMessage Accepted(string body = """{"accepted":0,"rejected":[]}""") =>
        new(HttpStatusCode.Accepted) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var recorded = new RecordedRequest(
            request.Method,
            request.RequestUri!,
            request.Headers.ToDictionary(h => h.Key, h => string.Join(" ", h.Value), StringComparer.OrdinalIgnoreCase),
            request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
        _requests.Enqueue(recorded);
        return respond is null ? Accepted() : respond(recorded);
    }
}

internal sealed record RecordedRequest(HttpMethod Method, Uri Uri, IReadOnlyDictionary<string, string> Headers, string Body)
{
    /// <summary>Number of items in the request's batch.</summary>
    public int BatchCount => System.Text.Json.JsonDocument.Parse(Body).RootElement.GetProperty("batch").GetArrayLength();
}
