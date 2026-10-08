using System.Net;
using StudentAdvisory.Application.Admin;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Admin;

/// <summary>
/// Admin paneli sayıları. Testler aynı veritabanını paylaştığı için kesin sayılar yerine
/// "işlemden önce / sonra" farkı ölçülür.
/// </summary>
[Collection(ApiTestGroup.Name)]
public class DashboardTests(ApiFactory factory)
{
    [Fact]
    public async Task Counts_ReflectPendingApprovalsStudentsWithoutAdvisorAndFailedLogins()
    {
        using var admin = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));
        var before = await GetAsync(admin);

        await factory.Data.CreateStudentAsync(approved: false);
        await factory.Data.CreateStudentAsync(); // onaylı, danışmansız
        var advisorOnly = await factory.CreateUserAsync(Roles.Advisor, isActive: false);
        using (var anonymous = factory.CreateApiClient())
        {
            (await AuthApi.LoginAsync(anonymous, advisorOnly.Email, "Yanlis-Sifre-123")).Dispose();
        }

        var after = await GetAsync(admin);
        Assert.Equal(before.Students.PendingApproval + 1, after.Students.PendingApproval);
        Assert.Equal(before.Students.WithoutAdvisor + 1, after.Students.WithoutAdvisor);
        Assert.Equal(before.Students.Total + 2, after.Students.Total);
        Assert.Equal(before.Users.Inactive + 1, after.Users.Inactive);
        Assert.Equal(before.Users.ByRole[Roles.Advisor] + 1, after.Users.ByRole[Roles.Advisor]);
        Assert.Equal(before.Security.FailedLoginsLast24Hours + 1, after.Security.FailedLoginsLast24Hours);
    }

    [Fact]
    public async Task AdvisorLoadsDepartmentsAndRecentTransfers_AreShown()
    {
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, newAdvisor) = await factory.Data.CreateAdvisorAsync(advisor.DepartmentId);
        await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        var (_, transferred) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id, lastName: "Aktarılan");
        using var officialClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));
        using var transfer = await officialClient.PutJsonAsync(
            $"/api/v1/students/{transferred.Id}/advisor", new AssignAdvisorRequest(newAdvisor.Id, "Yük dengeleme"));
        Assert.Equal(HttpStatusCode.OK, transfer.StatusCode);

        using var admin = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));
        var dashboard = await GetAsync(admin);

        var department = Assert.Single(dashboard.Departments, d => d.DepartmentId == advisor.DepartmentId);
        Assert.Equal(2, department.ActiveStudents);
        Assert.Equal(2, department.Advisors);

        var latest = dashboard.RecentAssignments[0];
        Assert.Equal(transferred.Id, latest.StudentId);
        Assert.True(latest.IsTransfer);
        Assert.Equal("Dr. Öğr. Üyesi Test Danışman", latest.FromAdvisor);
        Assert.Equal("Yük dengeleme", latest.Reason);
        Assert.Equal("Test SchoolOfficial", latest.AssignedBy);

        Assert.True(dashboard.Advisors.Total >= 2);
        Assert.True(dashboard.Advisors.MaxLoad >= 1);
    }

    private static async Task<DashboardDto> GetAsync(HttpClient admin)
    {
        using var response = await admin.GetAsync(new Uri("/api/v1/admin/dashboard", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<DashboardDto>();
    }
}
