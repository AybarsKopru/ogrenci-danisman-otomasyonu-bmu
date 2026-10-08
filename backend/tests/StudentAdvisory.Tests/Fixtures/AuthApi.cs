using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Auth;

namespace StudentAdvisory.Tests.Fixtures;

/// <summary>Testlerde auth uç noktalarını çağırmak için yardımcılar.</summary>
public static class AuthApi
{
    public const string Base = "/api/v1/auth";

    public static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync($"{Base}/login", new { email, password });

    public static async Task<(AuthResponse Body, string RefreshToken)> LoginSuccessfullyAsync(HttpClient client, TestUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        using var response = await LoginAsync(client, user.Email, user.Password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.ReadAsync<AuthResponse>(), GetRefreshToken(response));
    }

    public static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string? refreshToken) =>
        SendWithCookieAsync(client, $"{Base}/refresh", refreshToken);

    public static Task<HttpResponseMessage> LogoutAsync(HttpClient client, string refreshToken) =>
        SendWithCookieAsync(client, $"{Base}/logout", refreshToken);

    public static async Task<HttpResponseMessage> SendWithTokenAsync(HttpClient client, HttpMethod method, string url, string accessToken, object? body = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: TestJson.Options);
        }

        return await client.SendAsync(request);
    }

    public static Task<AuthResponse> ReadAuthResponseAsync(HttpResponseMessage response) => response.ReadAsync<AuthResponse>();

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

    private static async Task<HttpResponseMessage> SendWithCookieAsync(HttpClient client, string url, string? refreshToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        if (refreshToken is not null)
        {
            request.Headers.Add("Cookie", $"{RefreshTokenCookie.Name}={refreshToken}");
        }

        return await client.SendAsync(request);
    }
}
