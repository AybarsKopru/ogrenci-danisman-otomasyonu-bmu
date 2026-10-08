using System.Net;
using System.Text;
using ClosedXML.Excel;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Exports;

[Collection(ApiTestGroup.Name)]
public class ExportTests(ApiFactory factory)
{
    [Fact]
    public async Task Advisor_ExportsOnlyOwnStudents_AsExcel_WithoutNationalIds()
    {
        var (advisorUser, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, otherAdvisor) = await factory.Data.CreateAdvisorAsync(advisor.DepartmentId);
        var (_, mine1) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id, lastName: "Şahin");
        var (_, mine2) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id, lastName: "Çelik");
        var (_, other) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: otherAdvisor.Id);
        using var client = await factory.CreateClientForAsync(advisorUser);

        using var response = await client.GetAsync(new Uri("/api/v1/students/export?format=xlsx&sort=name", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType?.MediaType);
        Assert.EndsWith(".xlsx", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'), StringComparison.Ordinal);
        Assert.True(response.Headers.CacheControl?.NoStore);

        using var workbook = new XLWorkbook(await response.Content.ReadAsStreamAsync());
        var sheet = workbook.Worksheet(1);
        var cells = sheet.CellsUsed().Select(c => c.GetString()).ToList();
        Assert.Contains(mine1.StudentNumber, cells);
        Assert.Contains(mine2.StudentNumber, cells);
        Assert.DoesNotContain(other.StudentNumber, cells);
        Assert.DoesNotContain(cells, c => c.Contains(mine1.NationalId, StringComparison.Ordinal));
        Assert.Contains(cells, c => c.Contains("KVKK", StringComparison.Ordinal));

        // Türkçe alfabetik sıra: Çelik, Şahin'den önce
        var studentNumbers = sheet.Column(1).CellsUsed().Select(c => c.GetString()).ToList();
        Assert.True(studentNumbers.IndexOf(mine2.StudentNumber) < studentNumbers.IndexOf(mine1.StudentNumber));
    }

    [Fact]
    public async Task Staff_ExportsFilteredListAsPdf()
    {
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id, firstName: "Gülşen", lastName: "Öztürk");
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        using var response = await client.GetAsync(new Uri($"/api/v1/students/export?format=pdf&departmentId={advisor.DepartmentId}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.True(bytes.Length > 1000);
    }

    [Fact]
    public async Task Student_CannotExport()
    {
        var (studentUser, _) = await factory.Data.CreateStudentAsync();
        using var client = await factory.CreateClientForAsync(studentUser);

        using var response = await client.GetAsync(new Uri("/api/v1/students/export", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task TooManyRows_AsksForFilter()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        await factory.Data.CreateStudentAsync(department.Id);
        await factory.Data.CreateStudentAsync(department.Id);
        await using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("Export:MaxRows", "1"));
        using var client = limited.CreateClient();
        var official = await factory.CreateUserAsync(Roles.SchoolOfficial);
        var (login, _) = await AuthApi.LoginSuccessfullyAsync(client, official);

        using var response = await AuthApi.SendWithTokenAsync(
            client, HttpMethod.Get, $"/api/v1/students/export?departmentId={department.Id}", login.AccessToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("export.too_many_rows", await response.ReadErrorCodeAsync());
    }
}
