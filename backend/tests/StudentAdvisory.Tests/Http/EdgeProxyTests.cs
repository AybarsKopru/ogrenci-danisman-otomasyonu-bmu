using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Api.Http;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Http;

/// <summary>
/// Canlı düzen: Vercel (frontend/middleware.ts) her isteğe gizli anahtar ve kullanıcının IP'sini ekler, API bunu doğrular.
/// Render adresine doğrudan gelen istekler reddedilir; hız sınırı ve loglar Vercel'in bildirdiği IP'yi kullanır.
/// </summary>
[Collection(ApiTestGroup.Name)]
public class EdgeProxyTests(ApiFactory factory)
{
    private const string Secret = "testler-icin-vercel-gizli-anahtari-en-az-32-karakter";

    [Fact]
    public async Task RequestsWithoutTheVercelSecret_AreRejected()
    {
        await using var host = BehindVercel();
        using var client = host.CreateClient();

        using var direct = await SendAsync(client, HttpMethod.Get, "/api/v1/faculties", secret: null);
        using var wrongSecret = await SendAsync(client, HttpMethod.Get, "/api/v1/faculties", secret: Secret + "x");
        using var viaVercel = await SendAsync(client, HttpMethod.Get, "/api/v1/faculties", secret: Secret);

        Assert.Equal(HttpStatusCode.Forbidden, direct.StatusCode);
        Assert.Equal("proxy.direct_access_denied", await direct.ReadErrorCodeAsync());
        Assert.Equal(HttpStatusCode.Forbidden, wrongSecret.StatusCode);
        Assert.Equal(HttpStatusCode.OK, viaVercel.StatusCode);
        // Reddedilen yanıt da güvenlik başlıklarını taşır ve önbelleğe alınmaz
        Assert.True(direct.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task RenderHealthCheck_WorksWithoutSecret_ButDatabaseHealthDoesNot()
    {
        await using var host = BehindVercel();
        using var client = host.CreateClient();

        using var live = await SendAsync(client, HttpMethod.Get, "/api/health/live", secret: null);
        using var ready = await SendAsync(client, HttpMethod.Get, "/api/health", secret: null);

        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ready.StatusCode);
    }

    [Fact]
    public async Task RateLimitAndAuditLog_UseClientIpReportedByVercel_NotForwardedForHeader()
    {
        await using var host = BehindVercel(authPermitLimit: 2);
        using var client = host.CreateClient();
        const string clientA = "203.0.113.10";
        const string clientB = "203.0.113.11";

        // Saldırgan X-Forwarded-For değerini her istekte değiştirse de Vercel'in bildirdiği IP'ye göre sayılır
        using var first = await LoginAsync(client, clientA, forwardedFor: "198.51.100.1");
        using var second = await LoginAsync(client, clientA, forwardedFor: "198.51.100.2");
        using var blocked = await LoginAsync(client, clientA, forwardedFor: "198.51.100.3");
        using var otherClient = await LoginAsync(client, clientB, forwardedFor: "198.51.100.1");

        Assert.Equal(HttpStatusCode.Unauthorized, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, otherClient.StatusCode);

        // Güvenlik logunda da gerçek kullanıcı IP'si yazılır
        var traceId = first.Headers.GetValues("X-Request-Id").Single();
        var log = await factory.WithDbContextAsync(db => db.AuditLogs.AsNoTracking()
            .SingleAsync(l => l.TraceId == traceId && l.Action == AuditActions.LoginFailed));
        Assert.Equal(clientA, log.IpAddress);
    }

    [Theory]
    [InlineData("kisa-anahtar", "true")]
    [InlineData(Secret, "false")]
    public async Task InvalidSettings_PreventStartup(string secret, string reverseProxyEnabled)
    {
        await using var host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ReverseProxy:Enabled", reverseProxyEnabled);
            builder.UseSetting("ReverseProxy:SharedSecret", secret);
        });

        var error = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains("ReverseProxy:SharedSecret", error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("203.0.113.5", "203.0.113.5")]
    [InlineData("::ffff:203.0.113.5", "203.0.113.5")]
    [InlineData("2001:db8:1:2:3:4:5:6", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:2:ffff::1", "2001:db8:1:2::/64")]
    [InlineData(null, "unknown")]
    public void RateLimit_CountsIpv6ClientsPerSlash64Block(string? address, string expectedKey)
    {
        // IPv6'da bir kullanıcının elinde bütün bir /64 blok olur; adres değiştirerek sınır atlatılamamalı
        Assert.Equal(expectedKey, RateLimitingSetup.ClientKey(address is null ? null : IPAddress.Parse(address)));
    }

    private WebApplicationFactory<Program> BehindVercel(int authPermitLimit = 100000) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ReverseProxy:Enabled", "true");
            builder.UseSetting("ReverseProxy:SharedSecret", Secret);
            builder.UseSetting("RateLimiting:AuthPermitLimit", authPermitLimit.ToString(CultureInfo.InvariantCulture));
        });

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string clientIp, string forwardedFor) =>
        SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/auth/login",
            Secret,
            clientIp,
            forwardedFor,
            new { email = $"yok-{Guid.NewGuid():N}@test.local", password = "Yanlis-Sifre-123" });

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        string? secret,
        string? clientIp = null,
        string? forwardedFor = null,
        object? body = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(url, UriKind.Relative));
        if (secret is not null)
        {
            request.Headers.Add(EdgeProxyMiddleware.SecretHeader, secret);
        }

        if (clientIp is not null)
        {
            request.Headers.Add(EdgeProxyMiddleware.ClientIpHeader, clientIp);
        }

        if (forwardedFor is not null)
        {
            request.Headers.Add("X-Forwarded-For", forwardedFor);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request);
    }
}
