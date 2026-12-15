using LlmObservability.Sdk;
using LlmObservability.Sdk.Export;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

// Same namespace as AddLogging/AddHttpClient, so no extra using is needed in Program.cs.
namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers the LLM Observability SDK.</summary>
public static class LlmObservabilityServiceCollectionExtensions
{
    /// <summary>
    /// Adds the SDK and configures it in code.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.Services.AddLlmObservability(o =>
    /// {
    ///     o.Endpoint = new Uri("http://localhost:5080");
    ///     o.ApiKey = builder.Configuration["LlmObservability:ApiKey"];
    /// });
    /// </code>
    /// </example>
    /// <param name="services">The application's services.</param>
    /// <param name="configure">Sets the options. Endpoint and ApiKey are required.</param>
    /// <returns>The same <paramref name="services"/>, for chaining.</returns>
    public static IServiceCollection AddLlmObservability(
        this IServiceCollection services, Action<LlmObservabilityOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        AddCore(services).Configure(configure);
        return services;
    }

    /// <summary>
    /// Adds the SDK and binds its options from a configuration section.
    /// </summary>
    /// <example>
    /// <code>
    /// // appsettings.json: "LlmObservability": { "Endpoint": "http://localhost:5080" }
    /// // API key from user-secrets or the env var LlmObservability__ApiKey
    /// builder.Services.AddLlmObservability(builder.Configuration.GetSection("LlmObservability"));
    /// </code>
    /// </example>
    /// <param name="services">The application's services.</param>
    /// <param name="configuration">The section holding the options (usually <c>LlmObservability</c>).</param>
    /// <returns>The same <paramref name="services"/>, for chaining.</returns>
    public static IServiceCollection AddLlmObservability(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        AddCore(services).Bind(configuration);
        return services;
    }

    private static OptionsBuilder<LlmObservabilityOptions> AddCore(IServiceCollection services)
    {
        // TryAdd: calling AddLlmObservability twice doesn't register things twice.
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<LlmObservabilityOptions>, LlmObservabilityOptionsValidator>());
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(sp => new TelemetryQueue(
            sp.GetRequiredService<IOptions<LlmObservabilityOptions>>().Value.MaxQueueSize,
            sp.GetService<ILogger<TelemetryQueue>>() ?? NullLogger<TelemetryQueue>.Instance,
            sp.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton<ILlmTracer>(sp => new LlmTracer(
            sp.GetRequiredService<TelemetryQueue>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetService<ILogger<LlmTracer>>() ?? NullLogger<LlmTracer>.Instance));

        // Sending: a named HttpClient (apps can add a proxy or handlers via AddHttpClient("LlmObservability"))
        // and a hosted service that drains the queue in the background.
        services.AddHttpClient(LlmObservabilityConstants.HttpClientName, (sp, client) => TelemetrySender.ConfigureHttpClient(
            client, sp.GetRequiredService<IOptions<LlmObservabilityOptions>>().Value));
        services.TryAddSingleton(sp => new TelemetrySender(
            sp.GetRequiredService<IHttpClientFactory>(),
            sp.GetService<ILogger<TelemetrySender>>() ?? NullLogger<TelemetrySender>.Instance,
            sp.GetRequiredService<TimeProvider>()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, TelemetryExporter>(sp => new TelemetryExporter(
            sp.GetRequiredService<TelemetryQueue>(),
            sp.GetRequiredService<TelemetrySender>(),
            sp.GetRequiredService<IOptions<LlmObservabilityOptions>>().Value,
            sp.GetRequiredService<TimeProvider>(),
            sp.GetService<ILogger<TelemetryExporter>>() ?? NullLogger<TelemetryExporter>.Instance)));

        // Checked when the host starts, so a misconfigured app fails immediately with a clear message.
        return services.AddOptions<LlmObservabilityOptions>().ValidateOnStart();
    }
}
