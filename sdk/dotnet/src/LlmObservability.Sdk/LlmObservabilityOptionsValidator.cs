using Microsoft.Extensions.Options;

namespace LlmObservability.Sdk;

/// <summary>
/// Checks <see cref="LlmObservabilityOptions"/> and reports every problem at once.
/// Messages name the setting but never contain the API key itself.
/// </summary>
internal sealed class LlmObservabilityOptionsValidator : IValidateOptions<LlmObservabilityOptions>
{
    public ValidateOptionsResult Validate(string? name, LlmObservabilityOptions options)
    {
        var errors = new List<string>();

        if (options.Endpoint is null)
        {
            errors.Add("LlmObservability: 'Endpoint' is required (the server URL, e.g. http://localhost:5080).");
        }
        else if (!options.Endpoint.IsAbsoluteUri || options.Endpoint.Scheme is not ("http" or "https"))
        {
            errors.Add("LlmObservability: 'Endpoint' must be an absolute http or https URL.");
        }

        if (string.IsNullOrWhiteSpace(options.ApiKey))
        {
            errors.Add("LlmObservability: 'ApiKey' is required (create a project API key on the server).");
        }
        else if (!options.ApiKey.StartsWith(LlmObservabilityConstants.ApiKeyPrefix, StringComparison.Ordinal))
        {
            // A common mistake is pasting the LLM provider's key here. Don't echo the value.
            errors.Add($"LlmObservability: 'ApiKey' must be a project API key starting with '{LlmObservabilityConstants.ApiKeyPrefix}'.");
        }

        if (options.MaxBatchSize is < 1 or > LlmObservabilityConstants.ServerMaxBatchSize)
        {
            errors.Add($"LlmObservability: 'MaxBatchSize' must be between 1 and {LlmObservabilityConstants.ServerMaxBatchSize}.");
        }

        if (options.FlushInterval <= TimeSpan.Zero)
        {
            errors.Add("LlmObservability: 'FlushInterval' must be greater than zero.");
        }

        if (options.MaxQueueSize < options.MaxBatchSize)
        {
            errors.Add("LlmObservability: 'MaxQueueSize' must be at least 'MaxBatchSize'.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
