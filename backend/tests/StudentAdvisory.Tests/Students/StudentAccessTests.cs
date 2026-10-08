using System.Net;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Students;

/// <summary>
/// Projenin en kritik güvenlik kuralı: danışman yalnızca ŞU AN kendisine atanmış öğrencileri görür.
/// Kontrol her istekte backend'de yapılır; URL'de başka bir öğrencinin kimliğini yazmak işe yaramaz.
/// </summary>
[Collection(ApiTestGroup.Name)]
public class StudentAccessTests(ApiFactory factory)
{
    [Fact]
    public async Task Advisor_SeesOnlyOwnStudents_AndGets403ForOthers()
    {
        var (advisorUser, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, otherAdvisor) = await factory.Data.CreateAdvisorAsync(advisor.DepartmentId);
        var (_, myStudent) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        var (_, otherStudent) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: otherAdvisor.Id);
        var (_, unassigned) = await factory.Data.CreateStudentAsync(advisor.DepartmentId);
        using var client = await factory.CreateClientForAsync(advisorUser);

        using var list = await client.GetAsync(new Uri("/api/v1/students?pageSize=100", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var page = await list.ReadAsync<PagedResult<StudentListItemDto>>();
        Assert.Equal([myStudent.Id], page.Items.Select(s => s.Id));

        using var own = await client.GetAsync(new Uri($"/api/v1/students/{myStudent.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);

        foreach (var id in new[] { otherStudent.Id, unassigned.Id, Guid.NewGuid() })
        {
            using var forbidden = await client.GetAsync(new Uri($"/api/v1/students/{id}", UriKind.Relative));
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            Assert.Equal("student.access_denied", await forbidden.ReadErrorCodeAsync());
        }
    }

    [Fact]
    public async Task AfterTransfer_NewAdvisorSeesStudent_OldAdvisorGets403()
    {
        var (oldAdvisorUser, oldAdvisor) = await factory.Data.CreateAdvisorAsync();
        var (newAdvisorUser, newAdvisor) = await factory.Data.CreateAdvisorAsync(oldAdvisor.DepartmentId);
        var (_, student) = await factory.Data.CreateStudentAsync(oldAdvisor.DepartmentId, advisorId: oldAdvisor.Id);
        var official = await factory.CreateUserAsync(Roles.SchoolOfficial);
        using var officialClient = await factory.CreateClientForAsync(official);
        using var oldClient = await factory.CreateClientForAsync(oldAdvisorUser);
        using var newClient = await factory.CreateClientForAsync(newAdvisorUser);

        using var transfer = await officialClient.PutJsonAsync(
            $"/api/v1/students/{student.Id}/advisor", new AssignAdvisorRequest(newAdvisor.Id, "Danışman yük dengelemesi"));
        Assert.Equal(HttpStatusCode.OK, transfer.StatusCode);

        using var oldAccess = await oldClient.GetAsync(new Uri($"/api/v1/students/{student.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Forbidden, oldAccess.StatusCode);
        using var newAccess = await newClient.GetAsync(new Uri($"/api/v1/students/{student.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, newAccess.StatusCode);
    }

    [Fact]
    public async Task Advisor_SeesMaskedNationalId_StaffSeesFull()
    {
        var (advisorUser, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        var official = await factory.CreateUserAsync(Roles.SchoolOfficial);
        using var advisorClient = await factory.CreateClientForAsync(advisorUser);
        using var officialClient = await factory.CreateClientForAsync(official);

        var seenByAdvisor = await TestData.GetStudentAsync(student.Id, advisorClient);
        var seenByOfficial = await TestData.GetStudentAsync(student.Id, officialClient);

        Assert.True(seenByAdvisor.Personal.NationalIdMasked);
        Assert.Equal(TurkishNationalId.Mask(student.NationalId), seenByAdvisor.Personal.NationalId);
        Assert.False(seenByOfficial.Personal.NationalIdMasked);
        Assert.Equal(student.NationalId, seenByOfficial.Personal.NationalId);

        // Danışman velilere ve iletişim bilgilerine erişebilir
        Assert.NotEmpty(seenByAdvisor.Contact.Guardians);
        Assert.Equal(advisor.Id, seenByAdvisor.CurrentAdvisor?.Id);
    }

    [Theory]
    [InlineData("GET", "/api/v1/students")]
    [InlineData("POST", "/api/v1/students")]
    [InlineData("GET", "/api/v1/advisors")]
    [InlineData("GET", "/api/v1/users")]
    public async Task Student_CannotAccessStaffEndpoints(string method, string url)
    {
        var (studentUser, _) = await factory.Data.CreateStudentAsync();
        using var client = await factory.CreateClientForAsync(studentUser);

        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Advisor_CannotModifyStudentsOrAssignments()
    {
        var (advisorUser, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        using var client = await factory.CreateClientForAsync(advisorUser);

        using var assign = await client.PutJsonAsync($"/api/v1/students/{student.Id}/advisor", new AssignAdvisorRequest(advisor.Id, "kendime"));
        using var status = await client.PutJsonAsync(
            $"/api/v1/students/{student.Id}/academic-status", new ChangeAcademicStatusRequest(Domain.Entities.AcademicStatus.Graduated, 0));

        Assert.Equal(HttpStatusCode.Forbidden, assign.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, status.StatusCode);
    }

    [Fact]
    public async Task Staff_SearchFindsStudentsRegardlessOfTurkishCharacters_AndByNationalId()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var (_, student) = await factory.Data.CreateStudentAsync(department.Id, firstName: "Şükrü", lastName: "Çağlayan");
        var official = await factory.CreateUserAsync(Roles.SchoolOfficial);
        using var client = await factory.CreateClientForAsync(official);

        foreach (var term in new[] { "sukru caglayan", "ÇAĞLAYAN", "çağla", student.StudentNumber, student.NationalId })
        {
            using var response = await client.GetAsync(new Uri(
                $"/api/v1/students?departmentId={department.Id}&search={Uri.EscapeDataString(term)}", UriKind.Relative));
            var page = await response.ReadAsync<PagedResult<StudentListItemDto>>();
            Assert.Equal([student.Id], page.Items.Select(s => s.Id));
        }
    }

    [Fact]
    public async Task List_SortsNamesInTurkishAlphabeticalOrder()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        foreach (var lastName in new[] { "Şahin", "Çelik", "Işık", "Cengiz", "İnce", "Sağlam", "Güneş" })
        {
            await factory.Data.CreateStudentAsync(department.Id, lastName: lastName);
        }

        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));
        using var response = await client.GetAsync(new Uri($"/api/v1/students?departmentId={department.Id}&sort=name", UriKind.Relative));
        var page = await response.ReadAsync<PagedResult<StudentListItemDto>>();

        Assert.Equal(["Cengiz", "Çelik", "Güneş", "Işık", "İnce", "Sağlam", "Şahin"], page.Items.Select(s => s.LastName));
    }

    [Fact]
    public async Task List_SupportsFilteringAndPaging()
    {
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        await factory.Data.CreateStudentAsync(advisor.DepartmentId);
        await factory.Data.CreateStudentAsync(advisor.DepartmentId, approved: false);
        var official = await factory.CreateUserAsync(Roles.SchoolOfficial);
        using var client = await factory.CreateClientForAsync(official);

        async Task<PagedResult<StudentListItemDto>> ListAsync(string query)
        {
            using var response = await client.GetAsync(new Uri($"/api/v1/students?departmentId={advisor.DepartmentId}&{query}", UriKind.Relative));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.ReadAsync<PagedResult<StudentListItemDto>>();
        }

        Assert.Equal(3, (await ListAsync("")).TotalCount);
        Assert.Equal(1, (await ListAsync("registrationStatus=PendingApproval")).TotalCount);
        Assert.Equal(1, (await ListAsync("hasAdvisor=true")).TotalCount);
        Assert.Equal(1, (await ListAsync($"advisorId={advisor.Id}")).TotalCount);

        var firstPage = await ListAsync("page=1&pageSize=2");
        Assert.Equal(2, firstPage.Items.Count);
        Assert.Equal(2, firstPage.TotalPages);
    }

    [Fact]
    public async Task List_WithInvalidSortOrPageSize_Returns400()
    {
        var official = await factory.CreateUserAsync(Roles.SchoolOfficial);
        using var client = await factory.CreateClientForAsync(official);

        using var response = await client.GetAsync(new Uri("/api/v1/students?pageSize=1000&sort=password", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadValidationErrorsAsync();
        Assert.True(errors.ContainsKey("pageSize"));
        Assert.True(errors.ContainsKey("sort"));
    }
}
