using LlmObservability.Sdk.Export;
using LlmObservability.Sdk.Tests.Infrastructure;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LlmObservability.Sdk.Tests;

/// <summary><see cref="ILlmTracer"/>: grouping calls into one trace and keeping concurrent flows apart.</summary>
public sealed class LlmTracerTests : IDisposable
{
    private const string ApiKey = "llmobs_test-key-not-a-real-secret-0123456789abcd";
    private static readonly DateTimeOffset T0 = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    private readonly ManualTimeProvider _time = new(T0);
    private readonly ServiceProvider _provider;
    private readonly IChatClient _client;
    private readonly ILlmTracer _tracer;
    private readonly TelemetryQueue _queue;

    public LlmTracerTests()
    {
        var services = new ServiceCollection();
        services.AddLlmObservability(o =>
        {
            o.Endpoint = new Uri("http://localhost:5080");
            o.ApiKey = ApiKey;
        });
        services.AddSingleton<TimeProvider>(_time);
        services.AddChatClient(new FakeChatClient(async (_, _, ct) =>
        {
            await Task.Yield(); // a real async hop, like a network call
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok"));
        })
        {
            StreamingHandler = (_, _, _) => StreamOk(),
        }).UseLlmObservability();

        _provider = services.BuildServiceProvider();
        _client = _provider.GetRequiredService<IChatClient>();
        _tracer = _provider.GetRequiredService<ILlmTracer>();
        _queue = _provider.GetRequiredService<TelemetryQueue>();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Calls_inside_a_trace_share_it_and_the_trace_is_sent_once_when_disposed()
    {
        Guid traceId;
        using (var trace = _tracer.StartTrace(
            "support-reply", userId: "u-42", sessionId: "s-7", tags: ["support", "beta"],
            metadata: new Dictionary<string, object?> { ["ticket"] = 1234 }))
        {
            traceId = trace.Id;
            await CallAsync();
            _time.Advance(TimeSpan.FromSeconds(2));
            await CallAsync();

            var observations = ReadAll().Cast<ObservationItem>().ToList(); // no trace item yet
            Assert.Equal(2, observations.Count);
            Assert.All(observations, o => Assert.Equal(traceId, o.TraceId));
        }

        var sent = Assert.IsType<TraceItem>(Assert.Single(ReadAll()));
        Assert.Equal(traceId, sent.Id);
        Assert.Equal("support-reply", sent.Name);
        Assert.Equal("u-42", sent.UserId);
        Assert.Equal("s-7", sent.SessionId);
        Assert.Equal(["support", "beta"], sent.Tags);
        Assert.Equal(1234, sent.Metadata!.Value.GetProperty("ticket").GetInt32());
        Assert.Equal(T0, sent.StartTime);
        Assert.Equal(T0.AddSeconds(2), sent.EndTime);
    }

    [Fact]
    public async Task After_the_trace_ends_calls_get_their_own_automatic_trace_again()
    {
        using (_tracer.StartTrace("work"))
        {
        }

        _ = ReadAll();

        await CallAsync();

        var items = ReadAll();
        var trace = Assert.IsType<TraceItem>(items[0]);
        Assert.Equal(ObservabilityChatClient.DefaultName, trace.Name);
        Assert.Equal(trace.Id, Assert.IsType<ObservationItem>(items[1]).TraceId);
    }

    [Fact]
    public async Task Nested_trace_takes_over_and_the_outer_one_is_current_again_after_it()
    {
        using var outer = _tracer.StartTrace("outer");
        using (var inner = _tracer.StartTrace("inner"))
        {
            await CallAsync();
            Assert.Equal(inner.Id, LastObservation().TraceId);
        }

        await CallAsync();
        Assert.Equal(outer.Id, LastObservation().TraceId);
    }

    [Fact]
    public void Disposing_twice_sends_the_trace_once()
    {
        var trace = _tracer.StartTrace("work");

        trace.Dispose();
        trace.Dispose();

        Assert.Single(ReadAll());
    }

    [Fact]
    public async Task Disposing_the_outer_trace_first_does_not_leave_an_ended_trace_current()
    {
        var outer = _tracer.StartTrace("outer");
        var inner = _tracer.StartTrace("inner");

        outer.Dispose(); // out of order: inner is still current and keeps collecting
        await CallAsync();
        Assert.Equal(inner.Id, LastObservation().TraceId);

        inner.Dispose(); // the outer trace already ended, so no trace is current now
        _ = ReadAll();
        await CallAsync();

        Assert.Equal(ObservabilityChatClient.DefaultName, Assert.IsType<TraceItem>(ReadAll()[0]).Name);
    }

    [Fact]
    public async Task Concurrent_requests_with_their_own_traces_do_not_mix()
    {
        using var bothStarted = new CountdownEvent(2);

        async Task<Guid> RequestAsync(string name)
        {
            using var trace = _tracer.StartTrace(name);
            bothStarted.Signal();
            bothStarted.Wait(Ct); // both traces are open at the same time
            await CallAsync();
            await CallAsync();
            return trace.Id;
        }

        var ids = await Task.WhenAll(Task.Run(() => RequestAsync("a"), Ct), Task.Run(() => RequestAsync("b"), Ct));

        var observations = ReadAll().OfType<ObservationItem>().ToList();
        Assert.Equal(4, observations.Count);
        Assert.Equal(2, observations.Count(o => o.TraceId == ids[0]));
        Assert.Equal(2, observations.Count(o => o.TraceId == ids[1]));
    }

    [Fact]
    public async Task Tasks_started_inside_a_trace_share_it()
    {
        using var trace = _tracer.StartTrace("fan-out");

        await Task.WhenAll(Task.Run(CallAsync, Ct), Task.Run(CallAsync, Ct), CallAsync());

        var observations = ReadAll().OfType<ObservationItem>().ToList();
        Assert.Equal(3, observations.Count);
        Assert.All(observations, o => Assert.Equal(trace.Id, o.TraceId));
    }

    [Fact]
    public async Task Streaming_calls_join_the_open_trace()
    {
        using var trace = _tracer.StartTrace("stream");

        await foreach (var _ in _client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hi")], cancellationToken: Ct))
        {
        }

        Assert.Equal(trace.Id, Assert.IsType<ObservationItem>(Assert.Single(ReadAll())).TraceId);
    }

    [Fact]
    public void Values_over_the_server_limits_are_cut_and_empty_tags_dropped()
    {
        var tags = Enumerable.Range(0, 60).Select(i => $"tag-{i}").Append("").Append(new string('t', 300));

        using (_tracer.StartTrace(new string('n', 300), userId: new string('u', 300), tags: tags))
        {
        }

        var sent = Assert.IsType<TraceItem>(Assert.Single(ReadAll()));
        Assert.Equal(TelemetryContract.MaxNameLength, sent.Name!.Length);
        Assert.Equal(TelemetryContract.MaxUserOrSessionIdLength, sent.UserId!.Length);
        Assert.Equal(TelemetryContract.MaxTags, sent.Tags!.Count);
        Assert.All(sent.Tags, t => Assert.InRange(t.Length, 1, TelemetryContract.MaxTagLength));
    }

    [Fact]
    public void Metadata_that_cannot_be_serialized_is_left_out_and_the_trace_is_still_sent()
    {
        var node = new Node();
        node.Next = node; // a cycle: JSON can't represent it

        using (_tracer.StartTrace("work", metadata: new Dictionary<string, object?> { ["node"] = node }))
        {
        }

        var sent = Assert.IsType<TraceItem>(Assert.Single(ReadAll()));
        Assert.Equal("work", sent.Name);
        Assert.Null(sent.Metadata);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_trace_needs_a_name(string name)
    {
        Assert.Throws<ArgumentException>(() => _tracer.StartTrace(name));
    }

    [Fact]
    public void AddLlmObservability_registers_one_shared_tracer()
    {
        Assert.Same(_tracer, _provider.GetRequiredService<ILlmTracer>());
    }

    public void Dispose() => _provider.Dispose();

    private Task CallAsync() => _client.GetResponseAsync([new ChatMessage(ChatRole.User, "Hi")], cancellationToken: Ct);

    private List<TelemetryItem> ReadAll()
    {
        var items = new List<TelemetryItem>();
        while (_queue.Reader.TryRead(out var item))
        {
            items.Add(item);
        }

        return items;
    }

    private ObservationItem LastObservation() => ReadAll().OfType<ObservationItem>().Last();

    private static async IAsyncEnumerable<ChatResponseUpdate> StreamOk()
    {
        await Task.Yield();
        yield return new ChatResponseUpdate(ChatRole.Assistant, "ok");
    }

    private sealed class Node
    {
        public Node? Next { get; set; }
    }
}
