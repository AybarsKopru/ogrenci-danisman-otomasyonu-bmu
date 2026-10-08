namespace StudentAdvisory.Api.Security;

/// <summary>
/// Refresh token cookie'si. HttpOnly olduğu için JavaScript okuyamaz (XSS ile çalınamaz),
/// SameSite=Strict olduğu için başka sitelerden gelen isteklere eklenmez,
/// Path sayesinde yalnızca /api/v1/auth uç noktalarına gönderilir.
/// </summary>
public static class RefreshTokenCookie
{
    public const string Name = "refresh_token";
    public const string Path = "/api/v1/auth";

    public static void Append(HttpResponse response, string refreshToken, DateTimeOffset expiresAt)
    {
        ArgumentNullException.ThrowIfNull(response);
        var options = CreateOptions();
        options.Expires = expiresAt;
        response.Cookies.Append(Name, refreshToken, options);
    }

    public static void Delete(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Delete(Name, CreateOptions());
    }

    private static CookieOptions CreateOptions() => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        IsEssential = true,
    };
}
