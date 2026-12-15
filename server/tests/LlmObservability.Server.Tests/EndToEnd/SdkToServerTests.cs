using LlmObservability.Sdk;
using LlmObservability.Server.Domain;
using LlmObservability.Server.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LlmObservability.Server.Tests.EndToEnd;

/// <summary>The real SDK in a host, sending to the real server: proves the wire contract matches end to end.</summary>
public sealed class SdkToServerTests(PostgresFixture postgres)
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(15);

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Traced_chat_calls_reach_the_database_with_usage_and_totals()
    {
        var (connectionString, apiKey) = await postgres.CreateDatabaseWithApiKeyAsync(Ct);
        await using var server = new ServerFactory(connectionString);
        _ = server.Server; // start the in-memory server

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddLlmObservability(o =>
        {
            o.Endpoint = server.Server.BaseAddress;
            o.ApiKey = apiKey.PlainKey;
        });
        builder.Services.AddHttpClient(LlmObservabilityConstants.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => server.Server.CreateHandler());
        builder.Services.AddChatClient(new EchoChatClient()).UseLlmObservability();
        using var app = builder.Build();
        await app.StartAsync(Ct);

        var chat = app.Services.GetRequiredService<IChatClient>();
        var tracer = app.Services.GetRequiredService<ILlmTracer>();
        Guid traceId;
        using (var trace = tracer.StartTrace("support-reply", userId: "u-42", tags: ["e2e"]))
        {
            traceId = trace.Id;
            await chat.GetResponseAsync("Hello", cancellationToken: Ct);
            await chat.GetResponseAsync("Thanks", cancellationToken: Ct);
        }

        await app.StopAsync(Ct); // shutdown flush sends whatever is still queued

        var stored = await WaitForTraceAsync(connectionString, traceId);
        Assert.Equal("support-reply", stored.Name);
        Assert.Equal("u-42", stored.UserId);
        Assert.Equal(["e2e"], stored.Tags);
        Assert.Equal(apiKey.ApiKey.ProjectId, stored.ProjectId);
        Assert.Equal(20, stored.TotalInputTokens);
        Assert.Equal(10, stored.TotalOutputTokens);
        Assert.False(stored.HasError);

        await using var db = PostgresFixture.CreateContext(connectionString);
        var observations = await db.Observations.AsNoTracking().Where(o => o.TraceId == traceId).ToListAsync(Ct);
        Assert.Equal(2, observations.Count);
        Assert.All(observations, o =>
        {
            Assert.Equal(ObservationType.Generation, o.Type);
            Assert.Equal("echo-model", o.Model);
            Assert.Equal("echo", o.Provider);
            Assert.Equal(ObservationStatus.Success, o.Status);
        });
    }

    private async Task<Trace> WaitForTraceAsync(string connectionString, Guid traceId)
    {
        var deadline = DateTime.UtcNow + WaitLimit;
        while (true)
        {
            await using var db = PostgresFixture.CreateContext(connectionString);
            var trace = await db.Traces.AsNoTracking()
                .SingleOrDefaultAsync(t => t.Id == traceId && t.Name != null && t.TotalOutputTokens == 10, Ct);
            if (trace is not null)
            {
                return trace;
            }

            Assert.True(DateTime.UtcNow < deadline, "The SDK's data did not reach the database in time.");
            await Task.Delay(TimeSpan.FromMilliseconds(100), Ct);
        }
    }

    /// <summary>Answers every call with the same text and usage (10 input / 5 output tokens).</summary>
    private sealed class EchoChatClient : IChatClient
    {
        private static readonly ChatClientMetadata Metadata = new("echo", defaultModelId: "echo-model");

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "echo"))
            {
                Usage = new UsageDetails { InputTokenCount = 10, OutputTokenCount = 5 },
            });

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) =>
            serviceKey is null && serviceType == typeof(ChatClientMetadata) ? Metadata : null;

        public void Dispose()
        {
        }
    }
}
