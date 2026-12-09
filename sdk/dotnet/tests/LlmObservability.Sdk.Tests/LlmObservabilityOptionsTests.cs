namespace LlmObservability.Sdk.Tests;

public sealed class LlmObservabilityOptionsTests
{
    [Fact]
    public void New_options_have_no_endpoint_or_api_key()
    {
        var options = new LlmObservabilityOptions();

        Assert.Null(options.Endpoint);
        Assert.Null(options.ApiKey);
    }
}
