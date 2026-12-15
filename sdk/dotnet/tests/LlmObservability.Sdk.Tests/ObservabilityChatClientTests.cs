using System.Runtime.CompilerServices;
using LlmObservability.Sdk.Export;
using LlmObservability.Sdk.Tests.Infrastructure;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LlmObservability.Sdk.Tests;

/// <summary><c>.UseLlmObservability()</c>: what is recorded, and that the app's call is never affected.</summary>
public sealed class ObservabilityChatClientTests : IDisposable
{
    private const string ApiKey = "llmobs_test-key-not-a-real-secret-0123456789abcd";
    private static readonly DateTimeOffset T0 = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    private readonly ManualTimeProvider _time = new(T0);
    private readonly List<ServiceProvider> _providers = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Successful_call_is_recorded_as_a_trace_with_one_generation()
    {
        var (client, queue) = Create(new FakeChatClient((_, _, _) =>
        {
            _time.Advance(TimeSpan.FromMilliseconds(1500));
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "Hello!"))
            {
                ModelId = "gpt-4o-mini-2024-07-18",
                Usage = new UsageDetails { InputTokenCount = 12, OutputTokenCount = 3 },
            });
        }));

        var response = await client.GetResponseAsync(
            [new ChatMessage(ChatRole.User, "Hi")],
            new ChatOptions { ModelId = "gpt-4o-mini", Temperature = 0.2f, MaxOutputTokens = 50 },
            Ct);

        Assert.Equal("Hello!", response.Text);
        var (trace, observation) = SingleCall(queue);
        Assert.Equal(ObservabilityChatClient.DefaultName, trace.Name);
        Assert.Equal(T0, trace.StartTime);
        Assert.Equal(T0.AddMilliseconds(1500), trace.EndTime);

        Assert.Equal(trace.Id, observation.TraceId);
        Assert.Equal(TelemetryContract.Generation, observation.ObservationType);
        Assert.Equal(TelemetryContract.Success, observation.Status);
        Assert.Equal(T0, observation.StartTime);
        Assert.Equal(T0.AddMilliseconds(1500), observation.EndTime);
        Assert.Equal("fake-provider", observation.Provider);
        Assert.Equal("gpt-4o-mini-2024-07-18", observation.Model); // what actually answered wins
        Assert.Equal(new UsageItem(12, 3), observation.Usage);
        Assert.Contains("\"Hi\"", observation.Input!.Value.GetRawText(), StringComparison.Ordinal);
        Assert.Contains("\"Hello!\"", observation.Output!.Value.GetRawText(), StringComparison.Ordinal);
        Assert.Equal(0.2, observation.ModelParameters!.Value.GetProperty("temperature").GetDouble(), precision: 5);
        Assert.Equal(50, observation.ModelParameters!.Value.GetProperty("maxOutputTokens").GetInt32());
    }

    [Theory]
    [InlineData("requested-model", "requested-model")]
    [InlineData(null, "fake-default-model")]
    public async Task Model_falls_back_to_the_request_then_the_client_default(string? requested, string expected)
    {
        var (client, queue) = Create(Answering("ok"));

        await client.GetResponseAsync([new ChatMessage(ChatRole.User, "Hi")], new ChatOptions { ModelId = requested }, Ct);

        Assert.Equal(expected, SingleCall(queue).Observation.Model);
    }

    [Fact]
    public async Task Without_content_capture_only_metrics_are_recorded()
    {
        var (client, queue) = Create(Answering("secret answer"), captureContent: false);

        await client.GetResponseAsync([new ChatMessage(ChatRole.User, "secret question")], cancellationToken: Ct);

        var observation = SingleCall(queue).Observation;
        Assert.Null(observation.Input);
        Assert.Null(observation.Output);
        Assert.Equal(TelemetryContract.Success, observation.Status);
    }

    [Fact]
    public async Task Failing_call_rethrows_the_same_exception_and_records_an_error()
    {
        var failure = new HttpRequestException("429 Too Many Requests");
        var (client, queue) = Create(new FakeChatClient((_, _, _) => throw failure));

        var thrown = await Assert.ThrowsAsync<HttpRequestException>(
            () => client.GetResponseAsync([new ChatMessage(ChatRole.User, "Hi")], cancellationToken: Ct));

        Assert.Same(failure, thrown);
        var observation = SingleCall(queue).Observation;
        Assert.Equal(TelemetryContract.Error, observation.Status);
        Assert.Equal("HttpRequestException: 429 Too Many Requests", observation.ErrorMessage);
        Assert.Null(observation.Output);
        Assert.Null(observation.Usage);
        Assert.NotNull(observation.Input); // the prompt is still useful for debugging the failure
    }

    [Fact]
    public async Task Cancelled_call_is_rethrown_and_recorded_as_cancelled()
    {
        var (client, queue) = Create(new FakeChatClient((_, _, _) => throw new OperationCanceledException()));

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => client.GetResponseAsync([new ChatMessage(ChatRole.User, "Hi")], cancellationToken: Ct));

        Assert.Equal("The call was cancelled.", SingleCall(queue).Observation.ErrorMessage);
    }

    [Fact]
    public async Task Very_long_error_messages_are_cut_to_the_server_limit()
    {
        var (client, queue) = Create(new FakeChatClient((_, _, _) => throw new InvalidOperationException(new string('x', 20_000))));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.GetResponseAsync([new ChatMessage(ChatRole.User, "Hi")], cancellationToken: Ct));

        Assert.Equal(TelemetryContract.MaxErrorMessageLength, SingleCall(queue).Observation.ErrorMessage!.Length);
    }

    [Fact]
    public async Task Content_that_cannot_be_serialized_is_left_out_and_the_call_still_succeeds()
    {
        var (client, queue) = Create(Answering("ok"));
        var message = new ChatMessage(ChatRole.User, [new UnknownContent()]);

        var response = await client.GetResponseAsync([message], cancellationToken: Ct);

        Assert.Equal("ok", response.Text);
        var observation = SingleCall(queue).Observation;
        Assert.Null(observation.Input);
        Assert.NotNull(observation.Output);
    }

    [Fact]
    public async Task Streamed_updates_reach_the_app_unchanged_and_in_order()
    {
        ChatResponseUpdate[] sent = [Text("Hel"), Text("lo!"), Usage(12, 3)];
        var (client, _) = Create(FakeChatClient.Streaming((_, _, ct) => Stream(sent, ct: ct)));

        var received = new List<ChatResponseUpdate>();
        await foreach (var update in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], cancellationToken: Ct))
        {
            received.Add(update);
        }

        Assert.Equal(sent.Length, received.Count);
        for (var i = 0; i < sent.Length; i++)
        {
            Assert.Same(sent[i], received[i]);
        }
    }

    [Fact]
    public async Task Completed_stream_is_recorded_with_joined_text_model_and_usage()
    {
        var (client, queue) = Create(FakeChatClient.Streaming((_, _, ct) => Stream(
            [Text("Hel", modelId: "gpt-4o-mini-2024-07-18"), Text("lo!"), Usage(12, 3)], advanceEach: TimeSpan.FromMilliseconds(100), ct: ct)));

        await DrainAsync(client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], new ChatOptions { ModelId = "gpt-4o-mini" }, Ct));

        var (trace, observation) = SingleCall(queue);
        Assert.Equal(T0.AddMilliseconds(300), trace.EndTime);
        Assert.Equal(T0.AddMilliseconds(300), observation.EndTime);
        Assert.Equal(TelemetryContract.Success, observation.Status);
        Assert.Equal("gpt-4o-mini-2024-07-18", observation.Model);
        Assert.Equal(new UsageItem(12, 3), observation.Usage);
        Assert.Contains("\"Hello!\"", observation.Output!.Value.GetRawText(), StringComparison.Ordinal);
        Assert.Contains("\"Hi\"", observation.Input!.Value.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Failing_stream_rethrows_the_same_exception_and_records_the_partial_output()
    {
        var failure = new HttpRequestException("connection reset");
        var (client, queue) = Create(FakeChatClient.Streaming((_, _, ct) => Stream([Text("Partial")], thenThrow: failure, ct: ct)));

        var thrown = await Assert.ThrowsAsync<HttpRequestException>(
            () => DrainAsync(client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], cancellationToken: Ct)));

        Assert.Same(failure, thrown);
        var observation = SingleCall(queue).Observation;
        Assert.Equal(TelemetryContract.Error, observation.Status);
        Assert.Equal("HttpRequestException: connection reset", observation.ErrorMessage);
        Assert.Contains("\"Partial\"", observation.Output!.Value.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Stream_that_fails_before_the_first_update_is_recorded_as_an_error()
    {
        var failure = new InvalidOperationException("bad request");
        var (client, queue) = Create(FakeChatClient.Streaming((_, _, _) => throw failure));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => DrainAsync(client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], cancellationToken: Ct)));

        Assert.Same(failure, thrown);
        var observation = SingleCall(queue).Observation;
        Assert.Equal(TelemetryContract.Error, observation.Status);
        Assert.Null(observation.Output);
    }

    [Fact]
    public async Task Cancelled_stream_is_rethrown_and_recorded_as_cancelled()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var (client, queue) = Create(FakeChatClient.Streaming((_, _, ct) => Stream([Text("a"), Text("b"), Text("c")], ct: ct)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], cancellationToken: cts.Token))
            {
                await cts.CancelAsync();
            }
        });

        var observation = SingleCall(queue).Observation;
        Assert.Equal(TelemetryContract.Error, observation.Status);
        Assert.Equal("The call was cancelled.", observation.ErrorMessage);
    }

    [Fact]
    public async Task Stream_stopped_early_by_the_app_is_recorded_once_as_success_with_the_partial_output()
    {
        var (client, queue) = Create(FakeChatClient.Streaming((_, _, ct) => Stream([Text("first"), Text("second"), Usage(5, 2)], ct: ct)));

        await foreach (var _ in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], cancellationToken: Ct))
        {
            break; // the app has seen enough
        }

        var observation = SingleCall(queue).Observation; // exactly one trace + one observation
        Assert.Equal(TelemetryContract.Success, observation.Status);
        Assert.Null(observation.ErrorMessage);
        Assert.Null(observation.Usage); // usage comes with the last update, which was never read
        var output = observation.Output!.Value.GetRawText();
        Assert.Contains("\"first\"", output, StringComparison.Ordinal);
        Assert.DoesNotContain("second", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Stream_that_is_never_enumerated_is_not_recorded()
    {
        var (client, queue) = Create(FakeChatClient.Streaming((_, _, ct) => Stream([Text("unused")], ct: ct)));

        _ = client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], cancellationToken: Ct);

        Assert.False(queue.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Stream_without_content_capture_records_only_metrics()
    {
        var (client, queue) = Create(
            FakeChatClient.Streaming((_, _, ct) => Stream([Text("secret answer"), Usage(4, 2)], ct: ct)), captureContent: false);

        await DrainAsync(client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "secret question")], cancellationToken: Ct));

        var observation = SingleCall(queue).Observation;
        Assert.Null(observation.Input);
        Assert.Null(observation.Output);
        Assert.Equal(new UsageItem(4, 2), observation.Usage);
    }

    [Fact]
    public void UseLlmObservability_without_AddLlmObservability_explains_the_fix()
    {
        var services = new ServiceCollection();
        services.AddChatClient(Answering("ok")).UseLlmObservability();
        using var provider = services.BuildServiceProvider();

        var error = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IChatClient>());

        Assert.Contains("AddLlmObservability", error.Message, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        foreach (var provider in _providers)
        {
            provider.Dispose();
        }
    }

    private (IChatClient Client, TelemetryQueue Queue) Create(FakeChatClient inner, bool captureContent = true)
    {
        var services = new ServiceCollection();
        services.AddLlmObservability(o =>
        {
            o.Endpoint = new Uri("http://localhost:5080");
            o.ApiKey = ApiKey;
            o.CaptureContent = captureContent;
        });
        services.AddSingleton<TimeProvider>(_time);
        services.AddChatClient(inner).UseLlmObservability();
        var provider = services.BuildServiceProvider();
        _providers.Add(provider);
        return (provider.GetRequiredService<IChatClient>(), provider.GetRequiredService<TelemetryQueue>());
    }

    private static FakeChatClient Answering(string text) =>
        new((_, _, _) => Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, text))));

    private static ChatResponseUpdate Text(string text, string? modelId = null) =>
        new(ChatRole.Assistant, text) { ModelId = modelId };

    private static ChatResponseUpdate Usage(long input, long output) =>
        new(ChatRole.Assistant, [new UsageContent(new UsageDetails { InputTokenCount = input, OutputTokenCount = output })]);

    /// <summary>An inner stream like a real provider's: lazy, async, honouring cancellation, optionally failing at the end.</summary>
    private async IAsyncEnumerable<ChatResponseUpdate> Stream(
        IEnumerable<ChatResponseUpdate> updates,
        TimeSpan advanceEach = default,
        Exception? thenThrow = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        foreach (var update in updates)
        {
            await Task.Yield();
            ct.ThrowIfCancellationRequested();
            _time.Advance(advanceEach);
            yield return update;
        }

        if (thenThrow is not null)
        {
            throw thenThrow;
        }
    }

    private static async Task DrainAsync(IAsyncEnumerable<ChatResponseUpdate> stream)
    {
        await foreach (var _ in stream)
        {
        }
    }

    private static (TraceItem Trace, ObservationItem Observation) SingleCall(TelemetryQueue queue)
    {
        var items = new List<TelemetryItem>();
        while (queue.Reader.TryRead(out var item))
        {
            items.Add(item);
        }

        Assert.Equal(2, items.Count);
        return (Assert.IsType<TraceItem>(items[0]), Assert.IsType<ObservationItem>(items[1]));
    }

    /// <summary>A content type the JSON serializer doesn't know, like a custom type from another library.</summary>
    private sealed class UnknownContent : AIContent;
}
