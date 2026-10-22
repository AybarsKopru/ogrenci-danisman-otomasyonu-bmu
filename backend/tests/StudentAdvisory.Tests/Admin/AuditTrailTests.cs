using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentAdvisory.Application.Admin;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Notes;
using StudentAdvisory.Application.SchoolRegistry;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Admin;

/// <summary>Değiştirilemez log kaydı: veri değişiklikleri, güvenlik olayları ve kişisel veri erişimleri.</summary>
[Collection(ApiTestGroup.Name)]
public class AuditTrailTests(ApiFactory factory)
{
    [Fact]
    public async Task StudentChanges_AreLoggedAutomatically_WithActorAndMaskedNationalId()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var official = await factory.CreateUserAsync(Roles.SchoolOfficial);
        using var officialClient = await factory.CreateClientForAsync(official);
        var personal = Requests.Personal();

        using var created = await officialClient.PostJsonAsync(
            "/api/v1/students", new CreateStudentRequest($"log-{Guid.NewGuid():N}@test.local", personal, Requests.School(department.Id), Requests.Contact()));
        var student = await created.ReadAsync<StudentDetailDto>();
        using var updated = await officialClient.PutJsonAsync(
            $"/api/v1/students/{student.Id}",
            new UpdateStudentRequest(personal, Requests.School(department.Id, student.School.StudentNumber) with { ClassYear = 4 }, Requests.Contact(), student.Version));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var logs = await GetLogsAsync($"subjectStudentId={student.Id}&tableName=Students&category=DataChange");

        var createdLog = Assert.Single(logs, l => l.Action == AuditActions.Created);
        Assert.Equal(official.Id, createdLog.UserId);
        Assert.Equal("Test SchoolOfficial", createdLog.UserName);
        Assert.False(string.IsNullOrEmpty(createdLog.TraceId));
        var createdValues = createdLog.NewValues!.Value;
        Assert.Equal(TurkishNationalId.Mask(personal.NationalId), createdValues.GetProperty("NationalId").GetString());
        Assert.False(createdValues.TryGetProperty("SearchText", out _));
        Assert.False(createdValues.TryGetProperty("NationalIdHash", out _));

        // Güncellemede yalnızca değişen alanlar yazılır
        var updatedLog = Assert.Single(logs, l => l.Action == AuditActions.Updated);
        Assert.Equal(1, updatedLog.OldValues!.Value.GetProperty("ClassYear").GetInt32());
        Assert.Equal(4, updatedLog.NewValues!.Value.GetProperty("ClassYear").GetInt32());
        Assert.False(updatedLog.NewValues.Value.TryGetProperty("FirstName", out _));

        // Ham TC hiçbir log kaydında geçmez
        var raw = await RawLogsAsync(student.Id);
        Assert.DoesNotContain(personal.NationalId, raw, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoteContents_NeverAppearInLogs_EvenForAdmin()
    {
        var (advisorUser, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        using var advisorClient = await factory.CreateClientForAsync(advisorUser);
        const string secret = "Öğrenci aile içi sorunlar yaşadığını anlattı";

        using var created = await advisorClient.PostJsonAsync(
            $"/api/v1/students/{student.Id}/notes", new CreateNoteRequest(NoteType.Meeting, DateOnly.FromDateTime(DateTime.UtcNow), "Özel görüşme", secret));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var listed = await advisorClient.GetAsync(new Uri($"/api/v1/students/{student.Id}/notes", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);

        var logs = await GetLogsAsync($"subjectStudentId={student.Id}");
        var noteLog = Assert.Single(logs, l => l.TableName == "AdvisorNotes" && l.Action == AuditActions.Created);
        Assert.Equal("[gizli]", noteLog.NewValues!.Value.GetProperty("Content").GetString());
        Assert.Equal("[gizli]", noteLog.NewValues.Value.GetProperty("Subject").GetString());
        Assert.Contains(logs, l => l.Action == AuditActions.NotesViewed && l.UserId == advisorUser.Id);

        var raw = await RawLogsAsync(student.Id);
        Assert.DoesNotContain("aile içi", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("Özel görüşme", raw, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuditLogs_CannotBeUpdatedDeletedOrTruncated_EvenDirectlyInDatabase()
    {
        await factory.CreateUserAsync(Roles.Advisor); // en az bir log kaydı olsun

        foreach (var sql in new[]
        {
            "UPDATE \"AuditLogs\" SET \"Action\" = 'Tampered'",
            "DELETE FROM \"AuditLogs\"",
            "TRUNCATE \"AuditLogs\"",
        })
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => factory.WithDbContextAsync(db => db.Database.ExecuteSqlRawAsync(sql)));
            Assert.Contains("değiştirilemez", error.MessageText, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task SecurityEvents_AreLogged_ForFailedSuccessfulAndLockedLogins()
    {
        var user = await factory.CreateUserAsync(Roles.Student);
        var unknownEmail = $"yok-{Guid.NewGuid():N}@test.local";
        using var client = factory.CreateApiClient();

        (await AuthApi.LoginAsync(client, unknownEmail, "Yanlis-Sifre-123")).Dispose();
        (await AuthApi.LoginAsync(client, user.Email, user.Password)).Dispose();
        for (var i = 0; i < 5; i++)
        {
            (await AuthApi.LoginAsync(client, user.Email, "Yanlis-Sifre-123")).Dispose();
        }

        var userLogs = await GetLogsAsync($"category=Security&userId={user.Id}&pageSize=100");
        Assert.Single(userLogs, l => l.Action == AuditActions.LoginSucceeded);
        Assert.Equal(5, userLogs.Count(l => l.Action == AuditActions.LoginFailed && l.NewValues!.Value.GetProperty("reason").GetString() == "wrong_password"));
        Assert.Single(userLogs, l => l.Action == AuditActions.LockedOut);

        var unknown = await GetLogsAsync($"category=Security&action={AuditActions.LoginFailed}&pageSize=100");
        Assert.Contains(unknown, l => l.UserId is null && l.NewValues!.Value.GetProperty("email").GetString() == unknownEmail);
    }

    [Fact]
    public async Task PersonalDataAccess_IsLogged_IncludingWhetherNationalIdWasShown()
    {
        var (advisorUser, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        var official = await factory.CreateUserAsync(Roles.SchoolOfficial);
        using var officialClient = await factory.CreateClientForAsync(official);
        using var advisorClient = await factory.CreateClientForAsync(advisorUser);

        await TestData.GetStudentAsync(student.Id, officialClient);
        await TestData.GetStudentAsync(student.Id, advisorClient);
        using var export = await advisorClient.GetAsync(new Uri("/api/v1/students/export?format=pdf", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);

        var views = await GetLogsAsync($"subjectStudentId={student.Id}&action={AuditActions.StudentViewed}");
        Assert.True(Assert.Single(views, l => l.UserId == official.Id).NewValues!.Value.GetProperty("nationalIdShown").GetBoolean());
        Assert.False(Assert.Single(views, l => l.UserId == advisorUser.Id).NewValues!.Value.GetProperty("nationalIdShown").GetBoolean());

        var exportLog = Assert.Single(await GetLogsAsync($"action={AuditActions.StudentsExported}&userId={advisorUser.Id}"));
        Assert.Equal("Pdf", exportLog.NewValues!.Value.GetProperty("format").GetString());
        Assert.Equal(1, exportLog.NewValues.Value.GetProperty("rowCount").GetInt32());
    }

    [Fact]
    public async Task BackgroundImportChanges_AreAttributedToTheUserWhoApproved()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var record = FakeSchoolRegistry.Record(department.Code);
        factory.Registry.SetStudents(record);
        var official = await factory.CreateUserAsync(Roles.SchoolOfficial);
        using var client = await factory.CreateClientForAsync(official);

        using var started = await client.PostAsync(new Uri("/api/v1/imports/school-registry", UriKind.Relative), null);
        var job = await started.ReadAsync<ImportDto>();
        await factory.ProcessImportsAsync();
        using var ready = await client.GetAsync(new Uri($"/api/v1/imports/{job.Id}", UriKind.Relative));
        var preview = await ready.ReadAsync<ImportDto>();
        using var commit = await client.PostJsonAsync($"/api/v1/imports/{job.Id}/commit", new CommitImportRequest(preview.Version));
        await factory.ProcessImportsAsync();

        var studentId = await factory.WithDbContextAsync(db => db.Students.Where(s => s.StudentNumber == record.StudentNumber).Select(s => s.Id).SingleAsync());
        var createdLog = Assert.Single(await GetLogsAsync($"subjectStudentId={studentId}&tableName=Students&action={AuditActions.Created}"));
        Assert.Equal(official.Id, createdLog.UserId);
    }

    [Fact]
    public async Task AccountChanges_AreLogged_WithRoleNamesAndDeactivation()
    {
        var admin = await factory.CreateUserAsync(Roles.Admin);
        var target = await factory.CreateUserAsync(Roles.SchoolOfficial);
        using var adminClient = await factory.CreateClientForAsync(admin);

        using var deactivated = await adminClient.PostAsync(new Uri($"/api/v1/users/{target.Id}/deactivate", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.NoContent, deactivated.StatusCode);

        var userLogs = await GetLogsAsync($"tableName=Users&recordId={target.Id}");
        var deactivation = Assert.Single(userLogs, l => l.Action == AuditActions.Updated && l.NewValues!.Value.TryGetProperty("IsActive", out _));
        Assert.Equal(admin.Id, deactivation.UserId);
        Assert.False(deactivation.NewValues!.Value.GetProperty("IsActive").GetBoolean());

        var created = Assert.Single(userLogs, l => l.Action == AuditActions.Created);
        Assert.Equal("[ayarlandı]", created.NewValues!.Value.GetProperty("PasswordHash").GetString());

        // Rol atamasında rol kimliği yerine okunabilir rol adı da yazılır
        var roleLog = Assert.Single(
            await GetLogsAsync("tableName=UserRoles"),
            l => l.RecordId.StartsWith(target.Id.ToString(), StringComparison.Ordinal));
        Assert.Equal(Roles.SchoolOfficial, roleLog.NewValues!.Value.GetProperty("Role").GetString());
    }

    [Fact]
    public async Task Logs_AreShownInTurkish_WithRecordNameAndReadableValues()
    {
        var (_, student) = await factory.Data.CreateStudentAsync(firstName: "Ayşe", lastName: "Yılmaz");
        var official = await factory.CreateUserAsync(Roles.SchoolOfficial);
        using var officialClient = await factory.CreateClientForAsync(official);
        var detail = await TestData.GetStudentAsync(student.Id, officialClient);
        using var changed = await officialClient.PutJsonAsync(
            $"/api/v1/students/{student.Id}/academic-status", new ChangeAcademicStatusRequest(AcademicStatus.Frozen, detail.Version));
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);

        var log = Assert.Single(await GetLogsAsync($"subjectStudentId={student.Id}&tableName=Students&action={AuditActions.Updated}"));

        Assert.Equal($"Ayşe Yılmaz ({student.StudentNumber})", log.RecordLabel);
        var change = Assert.Single(log.Changes);
        Assert.Equal(new AuditChangeDto("AcademicStatus", "Akademik durum", "Aktif", "Kayıt dondurdu"), change);

        // Kimlik alanlarında kimlik yerine ad gösterilir (bölüm adı, kullanıcı adı)
        var created = Assert.Single(await GetLogsAsync($"subjectStudentId={student.Id}&tableName=Students&action={AuditActions.Created}"));
        Assert.Contains(created.Changes, c => c.Label == "Bölüm" && c.NewValue!.StartsWith("Test Bölümü", StringComparison.Ordinal));
        Assert.Contains(created.Changes, c => c.Label == "Sınıf" && c.NewValue == "2. sınıf");
        Assert.Contains(created.Changes, c => c.Label == "Doğum tarihi" && c.NewValue == "20.05.2005");
    }

    [Fact]
    public async Task AuditLogs_CanBeExportedToExcel_AndTheExportIsLogged()
    {
        var (_, student) = await factory.Data.CreateStudentAsync(firstName: "Excel", lastName: "Deneme");
        var admin = await factory.CreateUserAsync(Roles.Admin);
        using var adminClient = await factory.CreateClientForAsync(admin);

        using var response = await adminClient.GetAsync(new Uri($"/api/v1/admin/audit-logs/export?subjectStudentId={student.Id}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType?.MediaType);
        using var workbook = new ClosedXML.Excel.XLWorkbook(await response.Content.ReadAsStreamAsync());
        var cells = workbook.Worksheet(1).CellsUsed().Select(c => c.GetString()).ToList();
        Assert.Contains("Öğrenciler", cells);
        Assert.Contains("Oluşturuldu", cells);
        Assert.Contains(cells, c => c.StartsWith("Excel Deneme", StringComparison.Ordinal));
        Assert.Contains(cells, c => c.Contains("KVKK", StringComparison.Ordinal));
        Assert.Contains(cells, c => c.StartsWith("Filtre: İlgili öğrenci: Excel Deneme", StringComparison.Ordinal));

        var exportLog = Assert.Single(await GetLogsAsync($"action={AuditActions.AuditLogsExported}&userId={admin.Id}"));
        Assert.Equal(AuditCategory.DataAccess, exportLog.Category);
        Assert.Contains(exportLog.Changes, c => c.Label == "Dosya biçimi" && c.NewValue == "Excel");
    }

    [Fact]
    public void EveryAuditAction_HasATurkishLabel()
    {
        foreach (var action in AuditActions.All)
        {
            Assert.NotEqual(action, AuditLabels.Action(action));
        }
    }

    [Theory]
    [InlineData(Roles.SchoolOfficial)]
    [InlineData(Roles.Advisor)]
    public async Task OnlyAdminCanReadLogsAndDashboard(string role)
    {
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(role));

        using var logs = await client.GetAsync(new Uri("/api/v1/admin/audit-logs", UriKind.Relative));
        using var dashboard = await client.GetAsync(new Uri("/api/v1/admin/dashboard", UriKind.Relative));
        using var export = await client.GetAsync(new Uri("/api/v1/admin/audit-logs/export", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, logs.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, dashboard.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, export.StatusCode);
    }

    private async Task<IReadOnlyList<AuditLogDto>> GetLogsAsync(string query)
    {
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));
        using var response = await client.GetAsync(new Uri($"/api/v1/admin/audit-logs?pageSize=100&{query}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.ReadAsync<PagedResult<AuditLogDto>>()).Items;
    }

    /// <summary>Bir öğrenciyle ilgili tüm log kayıtlarının ham JSON'u (veritabanından).</summary>
    private Task<string> RawLogsAsync(Guid studentId) =>
        factory.WithDbContextAsync(async db =>
        {
            var rows = await db.AuditLogs.AsNoTracking()
                .Where(l => l.SubjectStudentId == studentId)
                .Select(l => new { l.OldValues, l.NewValues })
                .ToListAsync();
            return string.Join('\n', rows.Select(r => r.OldValues + r.NewValues));
        });
}
