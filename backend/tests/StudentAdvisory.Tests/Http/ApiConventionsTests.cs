using System.Net;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Http;

/// <summary>Tüm API için geçerli kurallar: hata biçimi, güvenlik başlıkları, hız sınırı.</summary>
[Collection(ApiTestGroup.Name)]
public class ApiConventionsTests(ApiFactory factory)
{
    [Fact]
    public async Task Errors_UseProblemDetailsWithCodeAndTraceId()
    {
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        using var response = await client.GetAsync(new Uri($"/api/v1/students/{Guid.NewGuid()}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.ReadAsync<ProblemDetails>();
        Assert.Equal("student.not_found", problem.Extensions["code"]?.ToString());
        Assert.False(string.IsNullOrEmpty(problem.Extensions["traceId"]?.ToString()));
        Assert.Equal("Öğrenci bulunamadı.", problem.Detail);
    }

    [Fact]
    public async Task Unauthenticated_Returns401ProblemInTurkish()
    {
        using var client = factory.CreateApiClient();

        using var response = await client.GetAsync(new Uri("/api/v1/students", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await response.ReadAsync<ProblemDetails>();
        Assert.Equal("Giriş yapmanız gerekiyor.", problem.Title);
        Assert.Equal("auth.unauthenticated", problem.Extensions["code"]?.ToString());
    }

    [Fact]
    public async Task MalformedJson_Returns400WithTurkishMessage()
    {
        using var client = factory.CreateApiClient();
        using var content = new StringContent("{ \"email\": 123, ", Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(new Uri("/api/v1/auth/login", UriKind.Relative), content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request.malformed", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task Responses_HaveSecurityHeaders_AndAreNotCached()
    {
        using var client = factory.CreateApiClient();

        using var response = await client.GetAsync(new Uri("/api/v1/faculties", UriKind.Relative));

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.True(response.Headers.Contains("X-Request-Id"));
    }

    [Fact]
    public async Task Login_IsRateLimited()
    {
        await using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:AuthPermitLimit", "3"));
        using var client = limited.CreateClient();

        for (var i = 0; i < 3; i++)
        {
            using var allowed = await AuthApi.LoginAsync(client, "yok@test.local", "Yanlis-Sifre-123");
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        using var blocked = await AuthApi.LoginAsync(client, "yok@test.local", "Yanlis-Sifre-123");
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal("rate_limit.exceeded", await blocked.ReadErrorCodeAsync());
        Assert.True(blocked.Headers.Contains("Retry-After"));
    }
}
