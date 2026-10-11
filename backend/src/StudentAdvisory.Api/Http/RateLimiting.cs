using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using StudentAdvisory.Application.Auth;

namespace StudentAdvisory.Api.Http;

public static class RateLimitPolicies
{
    /// <summary>Giriş, kayıt, şifre sıfırlama gibi kimlik doğrulamasız ve kaba kuvvete açık uç noktalar.</summary>
    public const string Auth = "auth";
}

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>IP başına, <see cref="AuthWindowSeconds"/> içinde izin verilen giriş/kayıt/şifre isteği sayısı.</summary>
    public int AuthPermitLimit { get; set; } = 10;

    public int AuthWindowSeconds { get; set; } = 60;

    /// <summary>Kullanıcı (giriş yapmamışsa IP) başına dakikada izin verilen toplam istek.</summary>
    public int GlobalPermitLimitPerMinute { get; set; } = 300;
}

public static class RateLimitingSetup
{
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddOptions<RateLimitingOptions>().BindConfiguration(RateLimitingOptions.SectionName);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                var problemDetails = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problemDetails.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = ApiProblems.TitleFor(StatusCodes.Status429TooManyRequests),
                        Detail = "Kısa sürede çok fazla istek gönderdiniz. Lütfen biraz bekleyip tekrar deneyin.",
                        Extensions = { ["code"] = "rate_limit.exceeded" },
                    },
                });
            };

            options.AddPolicy(RateLimitPolicies.Auth, httpContext =>
            {
                var settings = Settings(httpContext);
                return RateLimitPartition.GetFixedWindowLimiter(ClientIp(httpContext), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.AuthPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.AuthWindowSeconds),
                    QueueLimit = 0,
                });
            });

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                var settings = Settings(httpContext);
                var key = httpContext.User.FindFirstValue(AppClaimTypes.Subject) ?? ClientIp(httpContext);
                return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.GlobalPermitLimitPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                });
            });
        });

        return services;
    }

    private static RateLimitingOptions Settings(HttpContext httpContext) =>
        httpContext.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;

    // Reverse proxy arkasında gerçek istemci IP'si ForwardedHeaders / EdgeProxy ara katmanıyla buraya yazılır
    private static string ClientIp(HttpContext httpContext) => ClientKey(httpContext.Connection.RemoteIpAddress);

    /// <summary>
    /// Hız sınırının hangi kovaya sayılacağı. IPv6'da bir ev/telefon bağlantısına genelde bütün bir /64 blok verilir;
    /// her adres ayrı sayılsaydı saldırgan adres değiştirerek sınırı atlatabilirdi. Bu yüzden IPv6 adresleri /64 bloğuyla sayılır.
    /// </summary>
    public static string ClientKey(IPAddress? address) => address switch
    {
        null => "unknown",
        { IsIPv4MappedToIPv6: true } => address.MapToIPv4().ToString(),
        { AddressFamily: AddressFamily.InterNetworkV6 } => Prefix64(address),
        _ => address.ToString(),
    };

    private static string Prefix64(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return $"{new IPAddress(bytes)}/64";
    }
}
