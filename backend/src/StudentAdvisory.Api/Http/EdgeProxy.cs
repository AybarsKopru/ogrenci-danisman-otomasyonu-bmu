using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace StudentAdvisory.Api.Http;

/// <summary>"ReverseProxy" ayarları: API'nin önündeki ara sunucu (yerelde nginx, canlıda Vercel + Render).</summary>
public sealed class ReverseProxyOptions
{
    public const string SectionName = "ReverseProxy";

    /// <summary>
    /// API'ye yalnızca reverse proxy üzerinden ulaşılabiliyorsa açılır: istemci IP'si ve https bilgisi
    /// X-Forwarded-For / X-Forwarded-Proto başlıklarından okunur.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Canlıda (Vercel → Render) doludur. API yalnızca bu gizli anahtarı taşıyan istekleri kabul eder ve istemci IP'sini
    /// Vercel'in eklediği başlıktan alır (<see cref="EdgeProxyMiddleware"/>). Yerel/Docker sisteminde boştur.
    /// </summary>
    public string? SharedSecret { get; set; }

    public bool EdgeProxyEnabled => !string.IsNullOrEmpty(SharedSecret);
}

/// <summary>
/// Canlıda API'nin önünde Vercel vardır: Vercel'in ara kodu (frontend/middleware.ts) her isteğe gizli bir anahtar ve
/// kullanıcının gerçek IP'sini ekler. Render adresine doğrudan gelen (Vercel'i atlayan) istekler anahtarı bilmez ve
/// reddedilir; böylece hız sınırı ve loglar sahte IP başlıklarıyla atlatılamaz.
/// Tek istisna Render'ın sağlık kontrolüdür (<c>/api/health/live</c>): veritabanına dokunmaz, bilgi vermez.
/// </summary>
public sealed partial class EdgeProxyMiddleware(
    RequestDelegate next,
    IOptions<ReverseProxyOptions> options,
    IProblemDetailsService problemDetails,
    ILogger<EdgeProxyMiddleware> logger)
{
    /// <summary>Gizli anahtar başlığı (frontend/middleware.ts ile aynı ad).</summary>
    public const string SecretHeader = "X-Edge-Proxy-Secret";

    /// <summary>Kullanıcının gerçek IP'si (frontend/middleware.ts ile aynı ad).</summary>
    public const string ClientIpHeader = "X-Edge-Client-Ip";

    private static readonly PathString LivenessPath = new("/api/health/live");

    // Karşılaştırma sabit sürede yapılır (zamanlama saldırısıyla anahtar tahmin edilemesin); özetler eşit uzunluktadır
    private readonly byte[] _expectedHash = Hash(options.Value.SharedSecret ?? string.Empty);

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var headers = context.Request.Headers;
        var secret = headers[SecretHeader].ToString();
        var clientIp = headers[ClientIpHeader].ToString();
        // Anahtar uygulamanın geri kalanına (loglar, hata ayrıntıları) taşınmaz
        headers.Remove(SecretHeader);
        headers.Remove(ClientIpHeader);

        if (!IsValid(secret))
        {
            if (context.Request.Path.Equals(LivenessPath, StringComparison.OrdinalIgnoreCase))
            {
                await next(context);
                return;
            }

            LogDirectAccessRejected(logger, context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await problemDetails.WriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = ApiProblems.TitleFor(StatusCodes.Status403Forbidden),
                    Detail = "Bu adrese doğrudan erişilemez.",
                    Extensions = { ["code"] = "proxy.direct_access_denied" },
                },
            });
            return;
        }

        if (IPAddress.TryParse(clientIp, out var ip))
        {
            context.Connection.RemoteIpAddress = ip;
        }

        await next(context);
    }

    private bool IsValid(string secret) =>
        secret.Length > 0 && CryptographicOperations.FixedTimeEquals(Hash(secret), _expectedHash);

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));

    [LoggerMessage(Level = LogLevel.Information, Message = "Vercel'i atlayan doğrudan istek reddedildi: {Path}")]
    private static partial void LogDirectAccessRejected(ILogger logger, PathString path);
}
