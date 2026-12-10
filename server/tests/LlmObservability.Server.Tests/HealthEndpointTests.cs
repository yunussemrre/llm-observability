using System.Net;
using LlmObservability.Server.Tests.Infrastructure;

namespace LlmObservability.Server.Tests;

public sealed class HealthEndpointTests
{
    [Fact]
    public async Task Health_returns_200()
    {
        await using var factory = new ServerFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
