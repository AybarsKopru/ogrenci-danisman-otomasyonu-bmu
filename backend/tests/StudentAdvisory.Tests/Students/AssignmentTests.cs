using System.Net;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Students;

[Collection(ApiTestGroup.Name)]
public class AssignmentTests(ApiFactory factory)
{
    [Fact]
    public async Task Transfer_RequiresReason_AndKeepsHistory()
    {
        var (_, firstAdvisor) = await factory.Data.CreateAdvisorAsync();
        var (_, secondAdvisor) = await factory.Data.CreateAdvisorAsync(firstAdvisor.DepartmentId);
        var (_, student) = await factory.Data.CreateStudentAsync(firstAdvisor.DepartmentId, advisorId: firstAdvisor.Id);
        var official = await factory.CreateUserAsync(Roles.SchoolOfficial);
        using var client = await factory.CreateClientForAsync(official);
        var url = $"/api/v1/students/{student.Id}/advisor";

        using var withoutReason = await client.PutJsonAsync(url, new AssignAdvisorRequest(secondAdvisor.Id, null));
        Assert.Equal(HttpStatusCode.BadRequest, withoutReason.StatusCode);
        Assert.Equal("assignment.reason_required", await withoutReason.ReadErrorCodeAsync());

        using var transferred = await client.PutJsonAsync(url, new AssignAdvisorRequest(secondAdvisor.Id, "Bölüm değişikliği"));
        Assert.Equal(HttpStatusCode.OK, transferred.StatusCode);

        using var historyResponse = await client.GetAsync(new Uri($"/api/v1/students/{student.Id}/advisor-history", UriKind.Relative));
        var history = await historyResponse.ReadAsync<List<AssignmentHistoryItemDto>>();
        Assert.Equal(2, history.Count);
        Assert.Equal(secondAdvisor.Id, history[0].Advisor.Id);
        Assert.Null(history[0].EndedAt);
        Assert.Equal("Bölüm değişikliği", history[0].Reason);
        Assert.Equal(official.Id, history[0].AssignedByUserId);
        Assert.Equal("Test SchoolOfficial", history[0].AssignedByName);
        Assert.Equal(firstAdvisor.Id, history[1].Advisor.Id);
        Assert.NotNull(history[1].EndedAt);
    }

    [Fact]
    public async Task AssigningSameAdvisorAgain_Returns409()
    {
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));

        using var response = await client.PutJsonAsync($"/api/v1/students/{student.Id}/advisor", new AssignAdvisorRequest(advisor.Id, "tekrar"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("assignment.already_assigned", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task PendingStudent_CannotBeAssigned()
    {
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, approved: false);
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        using var response = await client.PutJsonAsync($"/api/v1/students/{student.Id}/advisor", new AssignAdvisorRequest(advisor.Id, null));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("assignment.student_not_assignable", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task InactiveAdvisor_CannotReceiveStudents()
    {
        var (_, inactiveAdvisor) = await factory.Data.CreateAdvisorAsync(isActive: false);
        var (_, student) = await factory.Data.CreateStudentAsync(inactiveAdvisor.DepartmentId);
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        using var response = await client.PutJsonAsync($"/api/v1/students/{student.Id}/advisor", new AssignAdvisorRequest(inactiveAdvisor.Id, null));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("advisor.inactive", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task UnknownAdvisor_Returns400()
    {
        var (_, student) = await factory.Data.CreateStudentAsync();
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        using var response = await client.PutJsonAsync($"/api/v1/students/{student.Id}/advisor", new AssignAdvisorRequest(Guid.NewGuid(), null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("advisor.not_found", await response.ReadErrorCodeAsync());
    }
}
