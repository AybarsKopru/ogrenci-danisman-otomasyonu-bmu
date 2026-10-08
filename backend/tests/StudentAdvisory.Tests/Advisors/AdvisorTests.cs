using System.Net;
using StudentAdvisory.Application.Advisors;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Advisors;

[Collection(ApiTestGroup.Name)]
public class AdvisorTests(ApiFactory factory)
{
    [Fact]
    public async Task Admin_CreatesAdvisor_InvitationIsQueued()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));
        var email = $"hoca-{Guid.NewGuid():N}@test.local";

        using var response = await client.PostJsonAsync(
            "/api/v1/advisors",
            new CreateAdvisorRequest(email, AcademicTitle.Professor, "Kemal", "Aydın", department.Id, "0312 555 44 33", "D Blok 12", "Cuma 09:00-11:00"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var advisor = await response.ReadAsync<AdvisorDetailDto>();
        Assert.Equal("Prof. Dr. Kemal Aydın", advisor.FullName);
        Assert.Equal("+903125554433", advisor.OfficePhone);
        Assert.Equal(0, advisor.ActiveStudentCount);
        Assert.NotNull(await factory.Data.LatestEmailAsync(email, "Hesabınız oluşturuldu"));
    }

    [Fact]
    public async Task SchoolOfficial_CannotCreateAdvisor()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        using var response = await client.PostJsonAsync(
            "/api/v1/advisors",
            new CreateAdvisorRequest($"x-{Guid.NewGuid():N}@test.local", AcademicTitle.Lecturer, "A", "B", department.Id, null, null, null));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task List_ShowsActiveStudentCounts()
    {
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        using var response = await client.GetAsync(new Uri($"/api/v1/advisors?departmentId={advisor.DepartmentId}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = Assert.Single((await response.ReadAsync<PagedResult<AdvisorListItemDto>>()).Items);
        Assert.Equal(2, item.ActiveStudentCount);
        Assert.True(item.IsActive);
    }

    [Fact]
    public async Task Advisor_UpdatesOwnOfficeHours_ButCannotChangeTitle()
    {
        var (advisorUser, _) = await factory.Data.CreateAdvisorAsync();
        using var client = await factory.CreateClientForAsync(advisorUser);
        using var mineResponse = await client.GetAsync(new Uri("/api/v1/me/advisor", UriKind.Relative));
        var mine = await mineResponse.ReadAsync<AdvisorDetailDto>();

        using var response = await client.PutJsonAsync(
            "/api/v1/me/advisor", new UpdateMyAdvisorProfileRequest("0312 111 22 33", "E Blok 5", "Salı 13:00-15:00", mine.Version));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.ReadAsync<AdvisorDetailDto>();
        Assert.Equal("Salı 13:00-15:00", updated.OfficeHours);
        Assert.Equal(mine.Title, updated.Title);

        // Unvan/bölüm değiştirmek Admin'e özel
        using var adminOnly = await client.PutJsonAsync(
            $"/api/v1/advisors/{mine.Id}",
            new UpdateAdvisorRequest(AcademicTitle.Professor, "X", "Y", mine.Department.Id, null, null, null, updated.Version));
        Assert.Equal(HttpStatusCode.Forbidden, adminOnly.StatusCode);
    }
}
