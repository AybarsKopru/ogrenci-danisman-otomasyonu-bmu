using System.Net;
using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Auth;

[Collection(ApiTestGroup.Name)]
public class RefreshTokenTests(ApiFactory factory)
{
    [Fact]
    public async Task Refresh_WithValidToken_IssuesNewTokensAndInvalidatesOldOne()
    {
        var user = await factory.CreateUserAsync(Roles.Advisor);
        using var client = factory.CreateApiClient();
        var (_, firstToken) = await AuthApi.LoginSuccessfullyAsync(client, user);

        using var refreshed = await AuthApi.RefreshAsync(client, firstToken);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var body = await AuthApi.ReadAuthResponseAsync(refreshed);
        Assert.Equal(user.Id, body.User.Id);
        var secondToken = AuthApi.GetRefreshToken(refreshed);
        Assert.NotEqual(firstToken, secondToken);

        // Eski token tek kullanımlıktı: tekrar kullanılamaz
        using var reused = await AuthApi.RefreshAsync(client, firstToken);
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);

        // Kısa süre içindeki tekrar (ör. iki sekme) oturumu düşürmez: yeni token çalışmaya devam eder
        using var withSecond = await AuthApi.RefreshAsync(client, secondToken);
        Assert.Equal(HttpStatusCode.OK, withSecond.StatusCode);
    }

    [Fact]
    public async Task Refresh_ReusingOldTokenLater_IsTreatedAsTheftAndClosesAllSessions()
    {
        var user = await factory.CreateUserAsync(Roles.Student);
        using var client = factory.CreateApiClient();
        var (_, firstToken) = await AuthApi.LoginSuccessfullyAsync(client, user);
        using var refreshed = await AuthApi.RefreshAsync(client, firstToken);
        var secondToken = AuthApi.GetRefreshToken(refreshed);

        // Eski token 5 dakika önce kullanılmış gibi yap
        await factory.WithDbContextAsync(db => db.RefreshTokens
            .Where(t => t.UserId == user.Id && t.RevokedAt != null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, DateTimeOffset.UtcNow.AddMinutes(-5))));

        using var reused = await AuthApi.RefreshAsync(client, firstToken);
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);

        // Çalınma şüphesiyle kullanıcının geçerli token'ı da iptal edildi
        using var withSecond = await AuthApi.RefreshAsync(client, secondToken);
        Assert.Equal(HttpStatusCode.Unauthorized, withSecond.StatusCode);
    }

    [Fact]
    public async Task Refresh_WithExpiredToken_Returns401()
    {
        var user = await factory.CreateUserAsync(Roles.Student);
        using var client = factory.CreateApiClient();
        var (_, token) = await AuthApi.LoginSuccessfullyAsync(client, user);

        await factory.WithDbContextAsync(db => db.RefreshTokens
            .Where(t => t.UserId == user.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1))));

        using var response = await AuthApi.RefreshAsync(client, token);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_WithoutCookie_Returns401()
    {
        using var client = factory.CreateApiClient();

        using var response = await AuthApi.RefreshAsync(client, refreshToken: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_ForDeactivatedAccount_Returns401()
    {
        var user = await factory.CreateUserAsync(Roles.Advisor);
        using var client = factory.CreateApiClient();
        var (_, token) = await AuthApi.LoginSuccessfullyAsync(client, user);

        await factory.WithDbContextAsync(db => db.Users
            .Where(u => u.Id == user.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false)));

        using var response = await AuthApi.RefreshAsync(client, token);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_RevokesRefreshTokenAndClearsCookie()
    {
        var user = await factory.CreateUserAsync(Roles.Student);
        using var client = factory.CreateApiClient();
        var (_, token) = await AuthApi.LoginSuccessfullyAsync(client, user);

        using var logout = await AuthApi.LogoutAsync(client, token);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains("expires=Thu, 01 Jan 1970", AuthApi.GetRefreshCookieHeader(logout), StringComparison.OrdinalIgnoreCase);

        using var refresh = await AuthApi.RefreshAsync(client, token);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }
}
