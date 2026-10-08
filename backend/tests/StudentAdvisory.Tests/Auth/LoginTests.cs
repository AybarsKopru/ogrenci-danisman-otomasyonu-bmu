using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Auth;

[Collection(ApiTestGroup.Name)]
public class LoginTests(ApiFactory factory)
{
    [Fact]
    public async Task Login_WithValidCredentials_ReturnsAccessTokenWithRolesAndSecureRefreshCookie()
    {
        var user = await factory.CreateUserAsync(Roles.Advisor);
        using var client = factory.CreateApiClient();

        using var response = await AuthApi.LoginAsync(client, user.Email, user.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await AuthApi.ReadAuthResponseAsync(response);
        Assert.Equal(user.Email, body.User.Email);
        Assert.Equal([Roles.Advisor], body.User.Roles);
        Assert.False(body.User.MustChangePassword);

        // Access token: doğru kullanıcı, rol claim'i ve 15 dakikalık ömür
        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(body.AccessToken);
        Assert.Equal(user.Id.ToString(), jwt.Subject);
        Assert.Contains(jwt.Claims, c => c.Type == AppClaimTypes.Role && c.Value == Roles.Advisor);
        Assert.DoesNotContain(jwt.Claims, c => c.Type == AppClaimTypes.MustChangePassword);
        Assert.Equal(TimeSpan.FromMinutes(15), jwt.ValidTo - jwt.IssuedAt);

        // Refresh token: JavaScript'in okuyamadığı, yalnızca HTTPS'te ve yalnızca /api/auth'a giden cookie
        var cookie = AuthApi.GetRefreshCookieHeader(response);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/v1/auth", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(AuthApi.GetRefreshToken(response), body.AccessToken, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401()
    {
        var user = await factory.CreateUserAsync(Roles.Student);
        using var client = factory.CreateApiClient();

        using var response = await AuthApi.LoginAsync(client, user.Email, "Yanlis-Sifre-123");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Login_WithUnknownEmail_Returns401()
    {
        using var client = factory.CreateApiClient();

        using var response = await AuthApi.LoginAsync(client, "olmayan-kullanici@test.local", ApiFactory.DefaultPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithInactiveAccount_Returns401()
    {
        var user = await factory.CreateUserAsync(Roles.Advisor, isActive: false);
        using var client = factory.CreateApiClient();

        using var response = await AuthApi.LoginAsync(client, user.Email, user.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithUnconfirmedEmail_Returns403WithCode()
    {
        var user = await factory.CreateUserAsync(Roles.Student, emailConfirmed: false);
        using var client = factory.CreateApiClient();

        using var response = await AuthApi.LoginAsync(client, user.Email, user.Password);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("auth.email_not_confirmed", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task Login_WithWrongPasswordForUnconfirmedEmail_DoesNotRevealEmailStatus()
    {
        var user = await factory.CreateUserAsync(Roles.Student, emailConfirmed: false);
        using var client = factory.CreateApiClient();

        using var response = await AuthApi.LoginAsync(client, user.Email, "Yanlis-Sifre-123");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.invalid_credentials", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task Login_AfterFiveWrongPasswords_LocksAccountEvenForCorrectPassword()
    {
        var user = await factory.CreateUserAsync(Roles.Student);
        using var client = factory.CreateApiClient();

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            using var failed = await AuthApi.LoginAsync(client, user.Email, "Yanlis-Sifre-123");
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        using var fifth = await AuthApi.LoginAsync(client, user.Email, "Yanlis-Sifre-123");
        Assert.Equal(HttpStatusCode.Locked, fifth.StatusCode);

        using var withCorrectPassword = await AuthApi.LoginAsync(client, user.Email, user.Password);
        Assert.Equal(HttpStatusCode.Locked, withCorrectPassword.StatusCode);
    }

    [Fact]
    public async Task Login_WithEmptyFields_Returns400WithTurkishMessages()
    {
        using var client = factory.CreateApiClient();

        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "", password = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains("E-posta", Assert.Single(problem.Errors["email"]), StringComparison.Ordinal);
        Assert.Contains("Şifre", Assert.Single(problem.Errors["password"]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401()
    {
        using var client = factory.CreateApiClient();

        using var response = await client.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithTamperedToken_Returns401()
    {
        var user = await factory.CreateUserAsync(Roles.Student);
        using var client = factory.CreateApiClient();
        var (login, _) = await AuthApi.LoginSuccessfullyAsync(client, user);

        // İmzanın son karakterini değiştir: imza doğrulaması başarısız olmalı
        var token = login.AccessToken;
        var tampered = token[..^1] + (token[^1] == 'A' ? 'B' : 'A');
        using var response = await AuthApi.SendWithTokenAsync(client, HttpMethod.Get, "/api/v1/auth/me", tampered);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithValidToken_ReturnsCurrentUser()
    {
        var user = await factory.CreateUserAsync(Roles.SchoolOfficial);
        using var client = factory.CreateApiClient();
        var (login, _) = await AuthApi.LoginSuccessfullyAsync(client, user);

        using var response = await AuthApi.SendWithTokenAsync(client, HttpMethod.Get, "/api/v1/auth/me", login.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<UserInfo>();
        Assert.NotNull(me);
        Assert.Equal(user.Id, me.Id);
        Assert.Equal([Roles.SchoolOfficial], me.Roles);
    }
}
