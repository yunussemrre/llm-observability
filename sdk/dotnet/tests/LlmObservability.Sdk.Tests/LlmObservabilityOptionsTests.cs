using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LlmObservability.Sdk.Tests;

/// <summary><c>AddLlmObservability</c> and the startup validation of its options.</summary>
public sealed class LlmObservabilityOptionsTests
{
    private const string ValidKey = "llmobs_test-key-not-a-real-secret-0123456789abcd";

    [Fact]
    public void Defaults_capture_content_and_batch_100_items_every_2_seconds()
    {
        var options = new LlmObservabilityOptions();

        Assert.True(options.CaptureContent);
        Assert.Equal(100, options.MaxBatchSize);
        Assert.Equal(TimeSpan.FromSeconds(2), options.FlushInterval);
        Assert.Equal(10_000, options.MaxQueueSize);
    }

    [Fact]
    public void Options_configured_in_code_are_used()
    {
        using var services = new ServiceCollection()
            .AddLlmObservability(o =>
            {
                o.Endpoint = new Uri("http://localhost:5080");
                o.ApiKey = ValidKey;
                o.CaptureContent = false;
            })
            .BuildServiceProvider();

        var options = services.GetRequiredService<IOptions<LlmObservabilityOptions>>().Value;

        Assert.Equal(new Uri("http://localhost:5080"), options.Endpoint);
        Assert.False(options.CaptureContent);
    }

    [Fact]
    public void Options_are_bound_from_a_configuration_section()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LlmObservability:Endpoint"] = "https://observability.example.com",
                ["LlmObservability:ApiKey"] = ValidKey,
                ["LlmObservability:MaxBatchSize"] = "50",
                ["LlmObservability:FlushInterval"] = "00:00:05",
            })
            .Build();
        using var services = new ServiceCollection()
            .AddLlmObservability(configuration.GetSection(LlmObservabilityConstants.ConfigurationSection))
            .BuildServiceProvider();

        var options = services.GetRequiredService<IOptions<LlmObservabilityOptions>>().Value;

        Assert.Equal(new Uri("https://observability.example.com"), options.Endpoint);
        Assert.Equal(ValidKey, options.ApiKey);
        Assert.Equal(50, options.MaxBatchSize);
        Assert.Equal(TimeSpan.FromSeconds(5), options.FlushInterval);
    }

    [Fact]
    public async Task Host_does_not_start_without_endpoint_and_api_key_and_lists_both()
    {
        using var host = BuildHost(_ => { });

        var error = await Assert.ThrowsAsync<OptionsValidationException>(
            () => host.StartAsync(TestContext.Current.CancellationToken));

        Assert.Contains(error.Failures, f => f.Contains("'Endpoint' is required", StringComparison.Ordinal));
        Assert.Contains(error.Failures, f => f.Contains("'ApiKey' is required", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("localhost:5080", "'Endpoint' must be an absolute http or https URL")]
    [InlineData("ftp://example.com", "'Endpoint' must be an absolute http or https URL")]
    public void Invalid_endpoint_is_rejected(string endpoint, string expected)
    {
        var failures = Validate(o =>
        {
            o.Endpoint = new Uri(endpoint, UriKind.RelativeOrAbsolute);
            o.ApiKey = ValidKey;
        });

        Assert.Contains(failures, f => f.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void Wrong_kind_of_api_key_is_rejected_without_echoing_it()
    {
        const string providerKey = "sk-proj-this-is-an-llm-provider-key";

        var failures = Validate(o =>
        {
            o.Endpoint = new Uri("http://localhost:5080");
            o.ApiKey = providerKey;
        });

        var failure = Assert.Single(failures);
        Assert.Contains("starting with 'llmobs_'", failure, StringComparison.Ordinal);
        Assert.DoesNotContain(providerKey, failure, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, 2, 10_000, "'MaxBatchSize' must be between 1 and 500")]
    [InlineData(501, 2, 10_000, "'MaxBatchSize' must be between 1 and 500")]
    [InlineData(100, 0, 10_000, "'FlushInterval' must be greater than zero")]
    [InlineData(100, 2, 50, "'MaxQueueSize' must be at least 'MaxBatchSize'")]
    public void Batch_settings_outside_their_limits_are_rejected(
        int maxBatchSize, int flushSeconds, int maxQueueSize, string expected)
    {
        var failures = Validate(o =>
        {
            o.Endpoint = new Uri("http://localhost:5080");
            o.ApiKey = ValidKey;
            o.MaxBatchSize = maxBatchSize;
            o.FlushInterval = TimeSpan.FromSeconds(flushSeconds);
            o.MaxQueueSize = maxQueueSize;
        });

        Assert.Contains(failures, f => f.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void Calling_AddLlmObservability_twice_registers_the_validator_once()
    {
        var services = new ServiceCollection();

        services.AddLlmObservability(o => o.ApiKey = ValidKey);
        services.AddLlmObservability(o => o.Endpoint = new Uri("http://localhost:5080"));

        Assert.Single(services, d => d.ServiceType == typeof(IValidateOptions<LlmObservabilityOptions>));
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<LlmObservabilityOptions>>().Value; // both applied, valid
        Assert.Equal(ValidKey, options.ApiKey);
    }

    private static IHost BuildHost(Action<LlmObservabilityOptions> configure)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddLlmObservability(configure);
        return builder.Build();
    }

    private static IEnumerable<string> Validate(Action<LlmObservabilityOptions> configure)
    {
        var options = new LlmObservabilityOptions();
        configure(options);
        var result = new LlmObservabilityOptionsValidator().Validate(name: null, options);
        return result.Failures ?? [];
    }
}
