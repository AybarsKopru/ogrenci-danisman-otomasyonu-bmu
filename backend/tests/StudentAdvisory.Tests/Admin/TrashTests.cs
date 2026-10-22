using System.Net;
using StudentAdvisory.Application.Admin;
using StudentAdvisory.Application.Advisors;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Notes;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Application.Trash;
using StudentAdvisory.Application.Users;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Admin;

/// <summary>Öğrenci ve danışman silme (çöp kutusu): yalnızca Admin, geri alınabilir, her adım log'da.</summary>
[Collection(ApiTestGroup.Name)]
public class TrashTests(ApiFactory factory)
{
    private const string Reason = "Yanlışlıkla açılmış mükerrer kayıt";

    [Fact]
    public async Task MovingStudentToTrash_HidesItEverywhere_ClosesAccountAndEndsAssignment()
    {
        var (advisorUser, advisor) = await factory.Data.CreateAdvisorAsync();
        var (studentUser, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        var admin = await factory.CreateUserAsync(Roles.Admin);
        using var adminClient = await factory.CreateClientForAsync(admin);
        using var studentClient = await factory.CreateClientForAsync(studentUser);
        using var advisorClient = await factory.CreateClientForAsync(advisorUser);

        using var moved = await MoveStudentAsync(adminClient, student.Id);
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);

        // Hiçbir ekranda görünmez
        using var detail = await adminClient.GetAsync(new Uri($"/api/v1/students/{student.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        using var list = await adminClient.GetAsync(new Uri($"/api/v1/students?search={student.StudentNumber}", UriKind.Relative));
        Assert.Empty((await list.ReadAsync<PagedResult<StudentListItemDto>>()).Items);
        using var advisorView = await advisorClient.GetAsync(new Uri($"/api/v1/students/{student.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Forbidden, advisorView.StatusCode);

        // Danışman ataması kapandı
        using var advisorDetail = await adminClient.GetAsync(new Uri($"/api/v1/advisors/{advisor.Id}", UriKind.Relative));
        Assert.Equal(0, (await advisorDetail.ReadAsync<AdvisorDetailDto>()).ActiveStudentCount);

        // Hesap kapandı: açık oturum anında düşer, yeniden giriş yapılamaz
        using var me = await studentClient.GetAsync(new Uri("/api/v1/me/student", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        using var anonymous = factory.CreateApiClient();
        using var login = await AuthApi.LoginAsync(anonymous, studentUser.Email, studentUser.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);

        // Çöp kutusunda kim, neden sildi görünür
        var item = Assert.Single(await ListTrashAsync(adminClient, TrashItemType.Student, student.StudentNumber));
        Assert.Equal(student.Id, item.Id);
        Assert.Equal(Reason, item.Reason);
        Assert.Equal(admin.Id, item.DeletedByUserId);
        Assert.Equal("Test Admin", item.DeletedByName);

        // Log: ayrı işlem adıyla, gerekçesiyle ve silen kişiyle
        var log = Assert.Single(await GetLogsAsync(adminClient, $"subjectStudentId={student.Id}&action={AuditActions.MovedToTrash}"));
        Assert.Equal(admin.Id, log.UserId);
        Assert.Contains(log.Changes, c => c.Label == "Silme gerekçesi" && c.NewValue == Reason);
        Assert.Contains(log.Changes, c => c.Label == "Silen" && c.NewValue == "Test Admin");
        Assert.StartsWith("Test Öğrenci", log.RecordLabel, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RestoringStudent_BringsBackRecordAndAccount_WithoutAdvisor()
    {
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        var (studentUser, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        var admin = await factory.CreateUserAsync(Roles.Admin);
        using var adminClient = await factory.CreateClientForAsync(admin);
        (await MoveStudentAsync(adminClient, student.Id)).Dispose();

        using var restored = await adminClient.PostAsync(new Uri($"/api/v1/trash/students/{student.Id}/restore", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.NoContent, restored.StatusCode);

        var detail = await TestData.GetStudentAsync(student.Id, adminClient);
        Assert.Null(detail.CurrentAdvisor);
        Assert.Empty(await ListTrashAsync(adminClient, TrashItemType.Student, student.StudentNumber));
        using var anonymous = factory.CreateApiClient();
        using var login = await AuthApi.LoginAsync(anonymous, studentUser.Email, studentUser.Password);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Single(await GetLogsAsync(adminClient, $"subjectStudentId={student.Id}&action={AuditActions.RestoredFromTrash}"));

        // Zaten çöp kutusunda olmayan kayıt geri alınamaz
        using var again = await adminClient.PostAsync(new Uri($"/api/v1/trash/students/{student.Id}/restore", UriKind.Relative), null);
        Assert.Equal("trash.not_found", await again.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task RestoringStudent_KeepsAccountClosed_IfItWasInactiveBeforeDeletion()
    {
        var (studentUser, student) = await factory.Data.CreateStudentAsync();
        using var adminClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));
        (await adminClient.PostAsync(new Uri($"/api/v1/users/{studentUser.Id}/deactivate", UriKind.Relative), null)).Dispose();

        (await MoveStudentAsync(adminClient, student.Id)).Dispose();
        (await adminClient.PostAsync(new Uri($"/api/v1/trash/students/{student.Id}/restore", UriKind.Relative), null)).Dispose();

        var account = await factory.WithDbContextAsync(db => db.Users.FindAsync(studentUser.Id).AsTask());
        Assert.False(account!.IsActive);
    }

    [Fact]
    public async Task TrashedStudent_StillBlocksANewRecordWithTheSameNationalId()
    {
        var (_, student) = await factory.Data.CreateStudentAsync();
        using var adminClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));
        (await MoveStudentAsync(adminClient, student.Id)).Dispose();

        var personal = Requests.Personal() with { NationalId = student.NationalId };
        using var created = await adminClient.PostJsonAsync(
            "/api/v1/students",
            new CreateStudentRequest($"yeni-{Guid.NewGuid():N}@test.local", personal, Requests.School(student.DepartmentId), Requests.Contact()));

        Assert.Equal(StudentErrors.DuplicateNationalId.Code, await created.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task AccountOfTrashedRecord_CannotBeActivatedFromUsersPage()
    {
        var (studentUser, student) = await factory.Data.CreateStudentAsync();
        using var adminClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));
        (await MoveStudentAsync(adminClient, student.Id)).Dispose();

        using var activated = await adminClient.PostAsync(new Uri($"/api/v1/users/{studentUser.Id}/activate", UriKind.Relative), null);

        Assert.Equal(UserErrors.InTrash.Code, await activated.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task AdvisorWithActiveStudents_CannotBeDeleted()
    {
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        using var adminClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));

        using var moved = await MoveAdvisorAsync(adminClient, advisor.Id);

        Assert.Equal(HttpStatusCode.Conflict, moved.StatusCode);
        Assert.Equal("trash.advisor_has_students", await moved.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task DeletedAdvisor_DisappearsFromLists_ButNotesStayWithTheStudent()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var (oldAdvisorUser, oldAdvisor) = await factory.Data.CreateAdvisorAsync(department.Id);
        var (newAdvisorUser, newAdvisor) = await factory.Data.CreateAdvisorAsync(department.Id);
        var (_, student) = await factory.Data.CreateStudentAsync(department.Id, advisorId: oldAdvisor.Id);
        using var adminClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));
        using var oldAdvisorClient = await factory.CreateClientForAsync(oldAdvisorUser);
        using var newAdvisorClient = await factory.CreateClientForAsync(newAdvisorUser);

        using var noted = await oldAdvisorClient.PostJsonAsync(
            $"/api/v1/students/{student.Id}/notes",
            new CreateNoteRequest(NoteType.Meeting, DateOnly.FromDateTime(DateTime.UtcNow), "Ders seçimi", "Görüşme yapıldı."));
        Assert.Equal(HttpStatusCode.Created, noted.StatusCode);
        using var transferred = await adminClient.PutJsonAsync($"/api/v1/students/{student.Id}/advisor", new AssignAdvisorRequest(newAdvisor.Id, "Bölüm içi denge"));
        Assert.Equal(HttpStatusCode.OK, transferred.StatusCode);

        using var moved = await MoveAdvisorAsync(adminClient, oldAdvisor.Id);
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);

        // Listeden ve atanabilir danışmanlardan kalkar
        using var advisors = await adminClient.GetAsync(new Uri($"/api/v1/advisors?departmentId={department.Id}", UriKind.Relative));
        Assert.Equal([newAdvisor.Id], (await advisors.ReadAsync<PagedResult<AdvisorListItemDto>>()).Items.Select(a => a.Id));
        using var assign = await adminClient.PutJsonAsync($"/api/v1/students/{student.Id}/advisor", new AssignAdvisorRequest(oldAdvisor.Id, "Geri aktarma"));
        Assert.Equal(HttpStatusCode.BadRequest, assign.StatusCode);

        // Notlar öğrencide kalır; yazan "Silinmiş danışman" olarak görünür
        using var notes = await newAdvisorClient.GetAsync(new Uri($"/api/v1/students/{student.Id}/notes", UriKind.Relative));
        var note = Assert.Single((await notes.ReadAsync<PagedResult<NoteDto>>()).Items);
        Assert.Equal("Silinmiş danışman", note.Author.FullName);

        // Atama geçmişi korunur
        using var history = await adminClient.GetAsync(new Uri($"/api/v1/students/{student.Id}/advisor-history", UriKind.Relative));
        Assert.Contains(await history.ReadAsync<List<AssignmentHistoryItemDto>>(), h => h.Advisor.FullName.EndsWith("(silindi)", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(Roles.SchoolOfficial)]
    [InlineData(Roles.Advisor)]
    public async Task OnlyAdminCanUseTrash(string role)
    {
        var (_, student) = await factory.Data.CreateStudentAsync();
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(role));

        using var moved = await client.PostJsonAsync($"/api/v1/trash/students/{student.Id}", new MoveToTrashRequest(Reason, 0));
        using var list = await client.GetAsync(new Uri("/api/v1/trash", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, moved.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
    }

    [Fact]
    public async Task MovingToTrash_RequiresReasonAndCurrentVersion()
    {
        var (_, student) = await factory.Data.CreateStudentAsync();
        using var adminClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));
        var detail = await TestData.GetStudentAsync(student.Id, adminClient);

        using var noReason = await adminClient.PostJsonAsync($"/api/v1/trash/students/{student.Id}", new MoveToTrashRequest("kısa", detail.Version));
        Assert.Contains("reason", (await noReason.ReadValidationErrorsAsync()).Keys);

        using var stale = await adminClient.PostJsonAsync($"/api/v1/trash/students/{student.Id}", new MoveToTrashRequest(Reason, detail.Version + 1));
        Assert.Equal("concurrency.conflict", await stale.ReadErrorCodeAsync());
    }

    private static async Task<HttpResponseMessage> MoveStudentAsync(HttpClient adminClient, Guid studentId)
    {
        var detail = await TestData.GetStudentAsync(studentId, adminClient);
        return await adminClient.PostJsonAsync($"/api/v1/trash/students/{studentId}", new MoveToTrashRequest(Reason, detail.Version));
    }

    private static async Task<HttpResponseMessage> MoveAdvisorAsync(HttpClient adminClient, Guid advisorId)
    {
        using var detail = await adminClient.GetAsync(new Uri($"/api/v1/advisors/{advisorId}", UriKind.Relative));
        var advisor = await detail.ReadAsync<AdvisorDetailDto>();
        return await adminClient.PostJsonAsync($"/api/v1/trash/advisors/{advisorId}", new MoveToTrashRequest(Reason, advisor.Version));
    }

    private static async Task<IReadOnlyList<TrashItemDto>> ListTrashAsync(HttpClient adminClient, TrashItemType type, string search)
    {
        using var response = await adminClient.GetAsync(new Uri($"/api/v1/trash?type={type}&search={search}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.ReadAsync<PagedResult<TrashItemDto>>()).Items;
    }

    private static async Task<IReadOnlyList<AuditLogDto>> GetLogsAsync(HttpClient adminClient, string query)
    {
        using var response = await adminClient.GetAsync(new Uri($"/api/v1/admin/audit-logs?pageSize=100&{query}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.ReadAsync<PagedResult<AuditLogDto>>()).Items;
    }
}
