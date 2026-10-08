using System.Net.Http.Headers;
using System.Net.Http.Json;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Auth;

namespace StudentAdvisory.Tests.Fixtures;

/// <summary>Testlerde auth uç noktalarını çağırmak için yardımcılar.</summary>
public static class AuthApi
{
    public static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password });

    public static async Task<(AuthResponse Body, string RefreshToken)> LoginSuccessfullyAsync(HttpClient client, TestUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        using var response = await LoginAsync(client, user.Email, user.Password);
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        return (await ReadAuthResponseAsync(response), GetRefreshToken(response));
    }

    public static async Task<HttpResponseMessage> RefreshAsync(HttpClient client, string? refreshToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        AddRefreshCookie(request, refreshToken);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> LogoutAsync(HttpClient client, string refreshToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        AddRefreshCookie(request, refreshToken);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> SendWithTokenAsync(HttpClient client, HttpMethod method, string url, string accessToken, object? body = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request);
    }

    public static async Task<AuthResponse> ReadAuthResponseAsync(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var body = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(body);
        return body;
    }

    /// <summary>Yanıttaki Set-Cookie başlığından refresh token değerini okur.</summary>
    public static string GetRefreshToken(HttpResponseMessage response) =>
        GetRefreshCookieHeader(response).Split(';')[0][(RefreshTokenCookie.Name.Length + 1)..];

    public static string GetRefreshCookieHeader(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            header => header.StartsWith(RefreshTokenCookie.Name + "=", StringComparison.Ordinal));
    }

    private static void AddRefreshCookie(HttpRequestMessage request, string? refreshToken)
    {
        if (refreshToken is not null)
        {
            request.Headers.Add("Cookie", $"{RefreshTokenCookie.Name}={refreshToken}");
        }
    }
}
