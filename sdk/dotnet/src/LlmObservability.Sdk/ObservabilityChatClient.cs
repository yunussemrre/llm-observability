using System.Runtime.CompilerServices;
using System.Text.Json;
using LlmObservability.Sdk.Export;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace LlmObservability.Sdk;

/// <summary>
/// Wraps an <see cref="IChatClient"/> and records every call (model, tokens, latency, errors and, if enabled,
/// prompt and response). Two rules:
/// <list type="bullet">
/// <item>The app's call is never changed: results and exceptions pass through untouched.</item>
/// <item>SDK problems never reach the app: they are logged and, at worst, the recording is lost.</item>
/// </list>
/// </summary>
internal sealed class ObservabilityChatClient(
    IChatClient innerClient,
    TelemetryQueue queue,
    LlmObservabilityOptions sdkOptions,
    TimeProvider timeProvider,
    ILogger<ObservabilityChatClient> logger) : DelegatingChatClient(innerClient)
{
    /// <summary>Name of the automatic trace (and observation) created for a call without an open trace.</summary>
    public const string DefaultName = "chat";

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        // Enumerate once: the messages are both sent and (optionally) recorded.
        var messageList = messages as IReadOnlyList<ChatMessage> ?? [.. messages];
        var start = StartCall();

        ChatResponse response;
        try
        {
            response = await base.GetResponseAsync(messageList, options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Record(messageList, options, start, response: null, ex);
            throw; // the app sees exactly the exception it would have seen without the SDK
        }

        Record(messageList, options, start, response, error: null);
        return response;
    }

    /// <summary>
    /// Passes every update to the app as soon as it arrives and records the call once, when the stream ends:
    /// completed (success), failed (error, with the partial output), cancelled (error) or stopped early by the app
    /// (success, with the partial output). A stream that is never enumerated makes no call and is not recorded.
    /// </summary>
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var messageList = messages as IReadOnlyList<ChatMessage> ?? [.. messages];
        var start = StartCall();
        var updates = new List<ChatResponseUpdate>();
        IAsyncEnumerator<ChatResponseUpdate>? enumerator = null;
        Exception? error = null;

        // `yield return` is not allowed inside try/catch, so the enumerator is driven by hand:
        // only the calls into the inner client are inside try/catch; the yield sits in try/finally.
        try
        {
            while (true)
            {
                ChatResponseUpdate update;
                try
                {
                    enumerator ??= base.GetStreamingResponseAsync(messageList, options, cancellationToken)
                        .GetAsyncEnumerator(cancellationToken);
                    if (!await enumerator.MoveNextAsync().ConfigureAwait(false))
                    {
                        break;
                    }

                    update = enumerator.Current;
                }
                catch (Exception ex)
                {
                    error = ex;
                    throw; // the app sees exactly the exception it would have seen without the SDK
                }

                updates.Add(update);
                yield return update;
            }
        }
        finally
        {
            // Runs on completion, on error and when the app stops enumerating early (break / dispose).
            try
            {
                if (enumerator is not null)
                {
                    await enumerator.DisposeAsync().ConfigureAwait(false);
                }
            }
            finally
            {
                Record(messageList, options, start, response: null, error, updates);
            }
        }
    }

    private void Record(
        IReadOnlyList<ChatMessage> messages,
        ChatOptions? chatOptions,
        CallStart start,
        ChatResponse? response,
        Exception? error,
        IReadOnlyList<ChatResponseUpdate>? streamedUpdates = null)
    {
        try
        {
            // A stream is recorded like a normal call: its updates are combined into one response
            // (text joined, model and usage taken from whichever update carried them).
            if (response is null && streamedUpdates is { Count: > 0 })
            {
                response = streamedUpdates.ToChatResponse();
            }

            var endTime = start.Time + timeProvider.GetElapsedTime(start.Timestamp);
            var metadata = InnerClient.GetService<ChatClientMetadata>();

            // Inside tracer.StartTrace(...) the call joins that trace (sent when the trace is disposed).
            // Otherwise it gets its own automatic trace.
            Guid traceId;
            if (start.Trace is { } openTrace)
            {
                traceId = openTrace.Id;
            }
            else
            {
                traceId = Guid.CreateVersion7();
                queue.Enqueue(new TraceItem
                {
                    Id = traceId,
                    Name = DefaultName,
                    StartTime = start.Time,
                    EndTime = endTime,
                });
            }

            queue.Enqueue(new ObservationItem
            {
                Id = Guid.CreateVersion7(),
                TraceId = traceId,
                ObservationType = TelemetryContract.Generation,
                Name = DefaultName,
                StartTime = start.Time,
                EndTime = endTime,
                Provider = TelemetryContract.Truncate(metadata?.ProviderName, TelemetryContract.MaxProviderLength),
                Model = TelemetryContract.Truncate(
                    response?.ModelId ?? chatOptions?.ModelId ?? metadata?.DefaultModelId, TelemetryContract.MaxModelLength),
                Input = sdkOptions.CaptureContent ? SerializeContent(messages) : null,
                Output = sdkOptions.CaptureContent && response is not null ? SerializeContent(response.Messages) : null,
                ModelParameters = SerializeModelParameters(chatOptions),
                Usage = response?.Usage is { } usage ? new UsageItem(usage.InputTokenCount, usage.OutputTokenCount) : null,
                Status = error is null ? TelemetryContract.Success : TelemetryContract.Error,
                ErrorMessage = error is null ? null : TelemetryContract.Truncate(Describe(error), TelemetryContract.MaxErrorMessageLength),
            });
        }
#pragma warning disable CA1031 // Catch-all on purpose: an SDK bug must never break the app's LLM call.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            logger.LogWarning(ex, "Could not record an LLM call; it will not appear in LLM observability.");
        }
    }

    /// <summary>Prompt or response as JSON. Content that can't be serialized is left out; the metrics are kept.</summary>
    private JsonElement? SerializeContent(IEnumerable<ChatMessage> messages)
    {
        try
        {
            return JsonSerializer.SerializeToElement(
                messages, AIJsonUtilities.DefaultOptions.GetTypeInfo(typeof(IEnumerable<ChatMessage>)));
        }
        catch (Exception ex) when (ex is NotSupportedException or JsonException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Could not serialize LLM message content; the call is recorded without it.");
            return null;
        }
    }

    /// <summary>The generation settings that influence the output and the cost; null when none is set.</summary>
    private static JsonElement? SerializeModelParameters(ChatOptions? options)
    {
        if (options is null)
        {
            return null;
        }

        var parameters = new Dictionary<string, object>();
        Add("temperature", options.Temperature);
        Add("maxOutputTokens", options.MaxOutputTokens);
        Add("topP", options.TopP);
        Add("topK", options.TopK);
        Add("frequencyPenalty", options.FrequencyPenalty);
        Add("presencePenalty", options.PresencePenalty);
        Add("seed", options.Seed);
        Add("stopSequences", options.StopSequences);

        return parameters.Count == 0
            ? null
            : JsonSerializer.SerializeToElement(parameters, TelemetryContract.JsonOptions);

        void Add(string name, object? value)
        {
            if (value is not null)
            {
                parameters[name] = value;
            }
        }
    }

    /// <summary>Taken when the call starts, so a stream that ends later still belongs to the right trace.</summary>
    private CallStart StartCall() =>
        new(timeProvider.GetUtcNow(), timeProvider.GetTimestamp(), LlmTraceContext.Current);

    private readonly record struct CallStart(DateTimeOffset Time, long Timestamp, LlmTrace? Trace);

    private static string Describe(Exception error) => error is OperationCanceledException
        ? "The call was cancelled."
        : $"{error.GetType().Name}: {error.Message}";
}
