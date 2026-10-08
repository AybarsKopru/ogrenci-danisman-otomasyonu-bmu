using System.Net;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests;

[Collection(ApiTestGroup.Name)]
public class HealthCheckTests(ApiFactory factory)
{
    [Theory]
    [InlineData("/api/health")]
    [InlineData("/api/health/live")]
    public async Task HealthEndpoints_ReturnOkWithoutLogin(string url)
    {
        using var client = factory.CreateApiClient();

        using var response = await client.GetAsync(new Uri(url, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
