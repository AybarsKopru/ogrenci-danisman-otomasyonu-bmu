namespace StudentAdvisory.Api.Http;

/// <summary>
/// Her yanıta güvenlik başlıkları ekler. API yalnızca JSON döndüğü için en kısıtlayıcı içerik politikası
/// (CSP) kullanılır. Kişisel veri içeren yanıtlar tarayıcı ve ara sunucu önbelleklerine yazılmaz.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";
        headers["X-Request-Id"] = ApiProblems.TraceId(context);

        // API dokümantasyon sayfası (yalnızca açıksa) kendi script/stillerini yükleyebilmeli
        if (!context.Request.Path.StartsWithSegments("/api/docs", StringComparison.OrdinalIgnoreCase))
        {
            headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            headers.CacheControl = "no-store";
            headers.Pragma = "no-cache";
        }

        return next(context);
    }
}
