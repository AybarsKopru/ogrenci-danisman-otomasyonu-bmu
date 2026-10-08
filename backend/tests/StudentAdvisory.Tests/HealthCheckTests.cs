using System.Net;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests;

[Collection(ApiTestGroup.Name)]
public class HealthCheckTests(ApiFactory factory)
{
    [Fact]
    public async Task HealthEndpoint_WithDatabaseUp_ReturnsOkWithoutLogin()
    {
        using var client = factory.CreateApiClient();

        using var response = await client.GetAsync(new Uri("/api/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
