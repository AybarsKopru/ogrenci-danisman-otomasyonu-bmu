using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Auth;

[Collection(ApiTestGroup.Name)]
public class ChangePasswordTests(ApiFactory factory)
{
    private const string NewPassword = "Yeni-Sifre-67890";

    [Fact]
    public async Task FirstLogin_MustChangePassword_ThenGetsFullAccessAndOldSessionsEnd()
    {
        var user = await factory.CreateUserAsync(Roles.Advisor, mustChangePassword: true);
        using var client = factory.CreateApiClient();

        // 1) İlk giriş: token "şifre değiştirmeli" işaretini taşır
        var (login, oldRefreshToken) = await AuthApi.LoginSuccessfullyAsync(client, user);
        Assert.True(login.User.MustChangePassword);
        Assert.Contains(ReadClaims(login.AccessToken), c => c.Type == AppClaimTypes.MustChangePassword);

        // 2) Şifre değiştirme
        using var response = await AuthApi.SendWithTokenAsync(
            client, HttpMethod.Post, "/api/v1/auth/change-password", login.AccessToken,
            new ChangePasswordRequest(user.Password, NewPassword));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var changed = await AuthApi.ReadAuthResponseAsync(response);

        // 3) Yeni token'da işaret yok, kullanıcı artık tam yetkili
        Assert.False(changed.User.MustChangePassword);
        Assert.DoesNotContain(ReadClaims(changed.AccessToken), c => c.Type == AppClaimTypes.MustChangePassword);

        // 4) Şifre değişmeden önceki oturum kapandı: hem refresh token hem de eski access token anında geçersiz
        using var oldRefresh = await AuthApi.RefreshAsync(client, oldRefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, oldRefresh.StatusCode);
        using var withOldAccessToken = await AuthApi.SendWithTokenAsync(client, HttpMethod.Get, "/api/v1/auth/me", login.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, withOldAccessToken.StatusCode);
        using var withNewAccessToken = await AuthApi.SendWithTokenAsync(client, HttpMethod.Get, "/api/v1/auth/me", changed.AccessToken);
        Assert.Equal(HttpStatusCode.OK, withNewAccessToken.StatusCode);

        // 5) Eski şifre geçersiz, yenisi geçerli
        using var withOld = await AuthApi.LoginAsync(client, user.Email, user.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, withOld.StatusCode);
        using var withNew = await AuthApi.LoginAsync(client, user.Email, NewPassword);
        Assert.Equal(HttpStatusCode.OK, withNew.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_WithWrongCurrentPassword_Returns400()
    {
        var user = await factory.CreateUserAsync(Roles.Student);
        using var client = factory.CreateApiClient();
        var (login, _) = await AuthApi.LoginSuccessfullyAsync(client, user);

        using var response = await AuthApi.SendWithTokenAsync(
            client, HttpMethod.Post, "/api/v1/auth/change-password", login.AccessToken,
            new ChangePasswordRequest("Yanlis-Sifre-123", NewPassword));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal("Mevcut şifre hatalı.", Assert.Single(problem!.Errors["currentPassword"]));
    }

    [Fact]
    public async Task ChangePassword_WithWeakNewPassword_ReturnsTurkishRuleMessages()
    {
        var user = await factory.CreateUserAsync(Roles.Student);
        using var client = factory.CreateApiClient();
        var (login, _) = await AuthApi.LoginSuccessfullyAsync(client, user);

        using var response = await AuthApi.SendWithTokenAsync(
            client, HttpMethod.Post, "/api/v1/auth/change-password", login.AccessToken,
            new ChangePasswordRequest(user.Password, "kisa"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        var errors = problem!.Errors["newPassword"];
        Assert.Contains("Şifre en az 10 karakter olmalı.", errors);
        Assert.Contains("Şifre en az bir rakam içermeli.", errors);
        Assert.Contains("Şifre en az bir büyük harf içermeli.", errors);
    }

    [Fact]
    public async Task ChangePassword_WithoutToken_Returns401()
    {
        using var client = factory.CreateApiClient();

        using var response = await client.PostAsJsonAsync(
            "/api/v1/auth/change-password", new ChangePasswordRequest(ApiFactory.DefaultPassword, NewPassword));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static IEnumerable<System.Security.Claims.Claim> ReadClaims(string accessToken) =>
        new JsonWebTokenHandler().ReadJsonWebToken(accessToken).Claims;
}
