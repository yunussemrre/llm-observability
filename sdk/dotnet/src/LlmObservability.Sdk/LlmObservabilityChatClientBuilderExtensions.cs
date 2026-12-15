using LlmObservability.Sdk;
using LlmObservability.Sdk.Export;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

// Same namespace as UseLogging/UseOpenTelemetry, so the call reads naturally after AddChatClient(...).
namespace Microsoft.Extensions.AI;

/// <summary>Adds LLM Observability to an <see cref="IChatClient"/> pipeline.</summary>
public static class LlmObservabilityChatClientBuilderExtensions
{
    /// <summary>
    /// Records every call made through this chat client. Requires <c>services.AddLlmObservability(...)</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.Services.AddChatClient(sp => openAiClient.GetChatClient("gpt-4o-mini").AsIChatClient())
    ///     .UseLlmObservability();
    /// </code>
    /// </example>
    /// <param name="builder">The chat client pipeline.</param>
    /// <returns>The same <paramref name="builder"/>, for chaining.</returns>
    public static ChatClientBuilder UseLlmObservability(this ChatClientBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder.Use((innerClient, services) =>
        {
            // A setup mistake, not a runtime problem: fail loudly when the client is first created.
            var queue = services.GetService<TelemetryQueue>() ?? throw new InvalidOperationException(
                "UseLlmObservability() needs the SDK services. Call services.AddLlmObservability(...) first.");

            return new ObservabilityChatClient(
                innerClient,
                queue,
                services.GetRequiredService<IOptions<LlmObservabilityOptions>>().Value,
                services.GetRequiredService<TimeProvider>(),
                services.GetService<ILogger<ObservabilityChatClient>>() ?? NullLogger<ObservabilityChatClient>.Instance);
        });
    }
}
