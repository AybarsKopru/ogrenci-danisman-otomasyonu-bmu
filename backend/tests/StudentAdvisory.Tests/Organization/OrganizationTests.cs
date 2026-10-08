using System.Net;
using StudentAdvisory.Application.Organization;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Organization;

[Collection(ApiTestGroup.Name)]
public class OrganizationTests(ApiFactory factory)
{
    [Fact]
    public async Task Faculties_ArePublic_AndInactiveOnesAreHidden()
    {
        var active = await factory.Data.CreateDepartmentAsync();
        var inactive = await factory.Data.CreateDepartmentAsync(active: false);
        using var client = factory.CreateApiClient();

        using var response = await client.GetAsync(new Uri("/api/v1/faculties", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var departmentIds = (await response.ReadAsync<List<FacultyDto>>()).SelectMany(f => f.Departments).Select(d => d.Id).ToList();
        Assert.Contains(active.Id, departmentIds);
        Assert.DoesNotContain(inactive.Id, departmentIds);
    }

    [Fact]
    public async Task Admin_CreatesFacultyAndDepartment_DuplicateCodeIsRejected()
    {
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

        using var facultyResponse = await client.PostJsonAsync("/api/v1/faculties", new CreateFacultyRequest($"İktisat Fakültesi {suffix}"));
        Assert.Equal(HttpStatusCode.OK, facultyResponse.StatusCode);
        var faculty = await facultyResponse.ReadAsync<FacultyDto>();

        using var departmentResponse = await client.PostJsonAsync("/api/v1/departments", new CreateDepartmentRequest(faculty.Id, "İşletme", $"i{suffix}"));
        Assert.Equal(HttpStatusCode.OK, departmentResponse.StatusCode);
        Assert.Equal($"I{suffix}", (await departmentResponse.ReadAsync<DepartmentDto>()).Code);

        using var duplicate = await client.PostJsonAsync("/api/v1/departments", new CreateDepartmentRequest(faculty.Id, "Ekonomi", $"I{suffix}"));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("department.duplicate_code", await duplicate.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task SchoolOfficial_CannotChangeOrganization()
    {
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        using var response = await client.PostJsonAsync("/api/v1/faculties", new CreateFacultyRequest("Yetkisiz Fakülte"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
