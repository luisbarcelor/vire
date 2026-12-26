using System.Net;

namespace Vire.Api.Tests;

public class HealthTests(ApiFixture api)
{
    [Fact]
    public async Task Health_endpoint_returns_ok()
    {
        var response = await api.CreateClient().GetAsync("/api/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
