using System.Net;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Users;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Users;

[Collection(ApiTestGroup.Name)]
public class UserAdminTests(ApiFactory factory)
{
    [Fact]
    public async Task Deactivation_EndsExistingSessionsImmediately()
    {
        var target = await factory.CreateUserAsync(Roles.SchoolOfficial);
        using var targetClient = factory.CreateApiClient();
        var (login, refreshToken) = await AuthApi.LoginSuccessfullyAsync(targetClient, target);
        using var adminClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));

        using var deactivated = await adminClient.PostAsync(new Uri($"/api/v1/users/{target.Id}/deactivate", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.NoContent, deactivated.StatusCode);

        // 15 dakikalık token süresi dolmasını beklemeden: eski access token, refresh token ve şifreyle giriş reddedilir
        using var withOldToken = await AuthApi.SendWithTokenAsync(targetClient, HttpMethod.Get, "/api/v1/auth/me", login.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, withOldToken.StatusCode);
        using var refresh = await AuthApi.RefreshAsync(targetClient, refreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        using var relogin = await AuthApi.LoginAsync(targetClient, target.Email, target.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, relogin.StatusCode);

        // Yeniden aktifleştirilince giriş yapabilir
        using var activated = await adminClient.PostAsync(new Uri($"/api/v1/users/{target.Id}/activate", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.NoContent, activated.StatusCode);
        using var afterActivation = await AuthApi.LoginAsync(targetClient, target.Email, target.Password);
        Assert.Equal(HttpStatusCode.OK, afterActivation.StatusCode);
    }

    [Fact]
    public async Task Admin_CannotDeactivateSelf()
    {
        var admin = await factory.CreateUserAsync(Roles.Admin);
        using var client = await factory.CreateClientForAsync(admin);

        using var response = await client.PostAsync(new Uri($"/api/v1/users/{admin.Id}/deactivate", UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("user.cannot_deactivate_self", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task AdvisorWithActiveStudents_CannotBeDeactivated()
    {
        var (advisorUser, advisor) = await factory.Data.CreateAdvisorAsync();
        await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));

        using var response = await client.PostAsync(new Uri($"/api/v1/users/{advisorUser.Id}/deactivate", UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("user.advisor_has_students", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task Admin_CreatesStaffUser_AndListsUsersByRole()
    {
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));
        var email = $"personel-{Guid.NewGuid():N}@test.local";

        using var created = await client.PostJsonAsync("/api/v1/users", new CreateStaffUserRequest(email, "Yeni Personel", Roles.SchoolOfficial));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.NotNull(await factory.Data.LatestEmailAsync(email, "Hesabınız oluşturuldu"));

        using var listed = await client.GetAsync(new Uri($"/api/v1/users?role={Roles.SchoolOfficial}&search={Uri.EscapeDataString(email)}", UriKind.Relative));
        var page = await listed.ReadAsync<PagedResult<UserListItemDto>>();
        var user = Assert.Single(page.Items);
        Assert.Equal([Roles.SchoolOfficial], user.Roles);
        Assert.False(user.EmailConfirmed);
    }

    [Fact]
    public async Task CreatingStudentOrAdvisorViaUsersEndpoint_IsRejected()
    {
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));

        using var response = await client.PostJsonAsync("/api/v1/users", new CreateStaffUserRequest($"x-{Guid.NewGuid():N}@test.local", "Ad Soyad", Roles.Student));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadValidationErrorsAsync()).ContainsKey("role"));
    }

    [Fact]
    public async Task SchoolOfficial_CannotManageUsers()
    {
        var target = await factory.CreateUserAsync(Roles.Advisor);
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        using var response = await client.PostAsync(new Uri($"/api/v1/users/{target.Id}/deactivate", UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
