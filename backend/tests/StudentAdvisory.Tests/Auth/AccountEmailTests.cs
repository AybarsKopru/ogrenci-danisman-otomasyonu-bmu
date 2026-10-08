using System.Net;
using StudentAdvisory.Application.Advisors;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Auth;

/// <summary>E-postayla gönderilen bağlantı akışları: şifre sıfırlama, davet ve doğrulama e-postası.</summary>
[Collection(ApiTestGroup.Name)]
public class AccountEmailTests(ApiFactory factory)
{
    private const string NewPassword = "Sifirlanan-Sifre-42";

    [Fact]
    public async Task ForgotPassword_ForUnknownEmail_ReturnsSameResponse_AndSendsNothing()
    {
        using var client = factory.CreateApiClient();
        var unknown = $"yok-{Guid.NewGuid():N}@test.local";

        using var response = await client.PostJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest(unknown));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(0, await factory.Data.CountEmailsAsync(unknown));
    }

    [Fact]
    public async Task PasswordReset_FullFlow_LinkIsSingleUse_AndOldSessionsEnd()
    {
        var user = await factory.CreateUserAsync(Roles.Advisor);
        using var client = factory.CreateApiClient();
        var (_, oldRefreshToken) = await AuthApi.LoginSuccessfullyAsync(client, user);

        using var forgot = await client.PostJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest(user.Email));
        Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
        var (userId, token) = TestData.ParseLink(await factory.Data.LatestEmailAsync(user.Email, "Şifre sıfırlama"));
        Assert.Equal(user.Id, userId);

        using var reset = await client.PostJsonAsync("/api/v1/auth/reset-password", new ResetPasswordRequest(userId, token, NewPassword));
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        // Aynı bağlantı ikinci kez kullanılamaz
        using var reused = await client.PostJsonAsync("/api/v1/auth/reset-password", new ResetPasswordRequest(userId, token, "Baska-Sifre-12345"));
        Assert.Equal(HttpStatusCode.BadRequest, reused.StatusCode);
        Assert.Equal("auth.invalid_link", await reused.ReadErrorCodeAsync());

        // Eski oturum kapandı, eski şifre geçersiz, yeni şifre geçerli
        using var oldRefresh = await AuthApi.RefreshAsync(client, oldRefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, oldRefresh.StatusCode);
        using var withOld = await AuthApi.LoginAsync(client, user.Email, user.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, withOld.StatusCode);
        using var withNew = await AuthApi.LoginAsync(client, user.Email, NewPassword);
        Assert.Equal(HttpStatusCode.OK, withNew.StatusCode);
    }

    [Fact]
    public async Task PasswordReset_TokenForAnotherUser_IsRejected()
    {
        var victim = await factory.CreateUserAsync(Roles.Admin);
        var attacker = await factory.CreateUserAsync(Roles.Student);
        using var client = factory.CreateApiClient();
        await client.PostJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest(attacker.Email));
        var (_, attackerToken) = TestData.ParseLink(await factory.Data.LatestEmailAsync(attacker.Email, "Şifre sıfırlama"));

        // Kendi bağlantısındaki token'ı başka kullanıcının kimliğiyle kullanmayı dener
        using var response = await client.PostJsonAsync("/api/v1/auth/reset-password", new ResetPasswordRequest(victim.Id, attackerToken, NewPassword));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("auth.invalid_link", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task Invitation_SetsPasswordAndLogsIn_LinkCannotBeReused()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        using var adminClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));
        var email = $"davet-{Guid.NewGuid():N}@test.local";
        using var created = await adminClient.PostJsonAsync(
            "/api/v1/advisors", new CreateAdvisorRequest(email, AcademicTitle.Lecturer, "Davetli", "Hoca", department.Id, null, null, null));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var (userId, token) = TestData.ParseLink(await factory.Data.LatestEmailAsync(email, "Hesabınız oluşturuldu"));
        using var client = factory.CreateApiClient();

        // Davet kabul edilmeden şifresiz hesapla giriş yapılamaz
        using var beforeAccept = await AuthApi.LoginAsync(client, email, NewPassword);
        Assert.Equal(HttpStatusCode.Unauthorized, beforeAccept.StatusCode);

        using var accepted = await client.PostJsonAsync("/api/v1/auth/accept-invitation", new AcceptInvitationRequest(userId, token, NewPassword));
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal([Roles.Advisor], (await accepted.ReadAsync<AuthResponse>()).User.Roles);

        using var again = await client.PostJsonAsync("/api/v1/auth/accept-invitation", new AcceptInvitationRequest(userId, token, "Baska-Sifre-12345"));
        Assert.NotEqual(HttpStatusCode.OK, again.StatusCode);

        using var login = await AuthApi.LoginAsync(client, email, NewPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task InvitationToken_CannotBeUsedAsPasswordResetToken()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        using var adminClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));
        var email = $"davet-{Guid.NewGuid():N}@test.local";
        await adminClient.PostJsonAsync(
            "/api/v1/advisors", new CreateAdvisorRequest(email, AcademicTitle.Lecturer, "Davetli", "Hoca", department.Id, null, null, null));
        var (userId, invitationToken) = TestData.ParseLink(await factory.Data.LatestEmailAsync(email, "Hesabınız oluşturuldu"));
        using var client = factory.CreateApiClient();

        using var response = await client.PostJsonAsync("/api/v1/auth/reset-password", new ResetPasswordRequest(userId, invitationToken, NewPassword));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("auth.invalid_link", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task ResendConfirmation_QueuesNewLinkOnlyForUnconfirmedAccounts()
    {
        var unconfirmed = await factory.CreateUserAsync(Roles.Student, emailConfirmed: false);
        var confirmed = await factory.CreateUserAsync(Roles.Student);
        using var client = factory.CreateApiClient();

        using var first = await client.PostJsonAsync("/api/v1/auth/resend-confirmation", new ResendConfirmationRequest(unconfirmed.Email));
        using var second = await client.PostJsonAsync("/api/v1/auth/resend-confirmation", new ResendConfirmationRequest(confirmed.Email));

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        Assert.Equal(1, await factory.Data.CountEmailsAsync(unconfirmed.Email));
        Assert.Equal(0, await factory.Data.CountEmailsAsync(confirmed.Email));
    }
}
