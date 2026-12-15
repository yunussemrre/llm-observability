using Microsoft.Extensions.AI;

namespace LlmObservability.Sdk.Tests.Infrastructure;

/// <summary>A chat client that answers with whatever the test's handler returns (or throws).</summary>
internal sealed class FakeChatClient(
    Func<IEnumerable<ChatMessage>, ChatOptions?, CancellationToken, Task<ChatResponse>> handler) : IChatClient
{
    public ChatClientMetadata Metadata { get; init; } = new("fake-provider", defaultModelId: "fake-default-model");

    /// <summary>Answers streaming calls; when not set, streaming calls throw <see cref="NotSupportedException"/>.</summary>
    public Func<IEnumerable<ChatMessage>, ChatOptions?, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>? StreamingHandler { get; init; }

    /// <summary>A client for streaming tests: the given handler answers streaming calls only.</summary>
    public static FakeChatClient Streaming(
        Func<IEnumerable<ChatMessage>, ChatOptions?, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>> streamingHandler) =>
        new((_, _, _) => throw new NotSupportedException("This fake only streams."))
        {
            StreamingHandler = streamingHandler,
        };

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        handler(messages, options, cancellationToken);

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        StreamingHandler is null
            ? throw new NotSupportedException("No streaming handler was set.")
            : StreamingHandler(messages, options, cancellationToken);

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType == typeof(ChatClientMetadata) ? Metadata : null;

    public void Dispose()
    {
    }
}
