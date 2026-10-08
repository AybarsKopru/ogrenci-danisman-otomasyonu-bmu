using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.SchoolRegistry;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.SchoolRegistry;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.SchoolRegistry;

/// <summary>Okul öğrenci bilgi sisteminden aktarım: önizleme → inceleme → onay → arka planda uygulama.</summary>
[Collection(ApiTestGroup.Name)]
public class ImportTests(ApiFactory factory)
{
    private const string StartUrl = "/api/v1/imports/school-registry";

    [Fact]
    public async Task FullFlow_PreviewClassifiesEveryRecord_CommitAppliesOnlyValidChanges()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var (_, changed) = await factory.Data.CreateStudentAsync(department.Id);
        var (_, unchanged) = await factory.Data.CreateStudentAsync(department.Id);
        var (_, pending) = await factory.Data.CreateStudentAsync(department.Id, approved: false);
        var (_, numberOwner) = await factory.Data.CreateStudentAsync(department.Id);
        var newStudent = FakeSchoolRegistry.Record(department.Code, firstName: "Yeni", lastName: "Gelen");

        factory.Registry.SetStudents(
            newStudent,
            FakeSchoolRegistry.RecordOf(changed, department.Code) with { ClassYear = 3 },
            FakeSchoolRegistry.RecordOf(unchanged, department.Code),
            FakeSchoolRegistry.RecordOf(pending, department.Code),
            FakeSchoolRegistry.Record(department.Code, studentNumber: numberOwner.StudentNumber), // numara başkasında, TC farklı
            FakeSchoolRegistry.Record(department.Code, nationalId: "12345678901"), // geçersiz TC
            FakeSchoolRegistry.Record("YOK", firstName: "Bilinmeyen"), // bilinmeyen bölüm
            FakeSchoolRegistry.Record(department.Code, status: AcademicStatus.Graduated)); // sistemde olmayan mezun

        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        // 1) Başlat: iş arka planda yapılır
        using var started = await client.PostAsync(new Uri(StartUrl, UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var job = await started.ReadAsync<ImportDto>();
        Assert.Equal(ImportStatus.Pending, job.Status);

        // 2) Önizleme hazırlanır
        await factory.ProcessImportsAsync();
        var preview = await GetAsync(client, job.Id);
        Assert.Equal(ImportStatus.Ready, preview.Status);
        Assert.Equal(8, preview.TotalRows);
        Assert.Equal(new ImportCountsDto(8, Create: 1, Update: 1, Unchanged: 1, PendingRegistration: 1, Conflict: 1, Invalid: 2, Ignored: 1, Applied: 0, Failed: 0), preview.Counts);

        var updateRow = Assert.Single(await GetRowsAsync(client, job.Id, "action=Update"));
        Assert.Contains("Sınıf: 2 → 3", updateRow.Messages);
        var invalidRows = await GetRowsAsync(client, job.Id, "action=Invalid");
        Assert.Contains(invalidRows, r => r.Messages.Any(m => m.Contains("TC kimlik", StringComparison.Ordinal)));
        Assert.Contains(invalidRows, r => r.Messages.Any(m => m.Contains("Bölüm kodu 'YOK'", StringComparison.Ordinal)));

        // 3) Onay: uygulama arka planda
        using var committed = await client.PostJsonAsync($"/api/v1/imports/{job.Id}/commit", new CommitImportRequest(preview.Version));
        Assert.Equal(HttpStatusCode.Accepted, committed.StatusCode);
        Assert.Equal(ImportStatus.Committing, (await committed.ReadAsync<ImportDto>()).Status);

        await factory.ProcessImportsAsync();
        var result = await GetAsync(client, job.Id);
        Assert.Equal(ImportStatus.Completed, result.Status);
        Assert.Equal(2, result.Counts.Applied);
        Assert.Equal(0, result.Counts.Failed);
        Assert.Equal(8, result.ProcessedRows);

        // Yeni öğrenci onaylı olarak açıldı ve davet e-postası kuyrukta
        var created = await factory.WithDbContextAsync(db => db.Students.AsNoTracking().Include(s => s.Guardians).SingleAsync(s => s.StudentNumber == newStudent.StudentNumber));
        Assert.Equal(RegistrationStatus.Approved, created.RegistrationStatus);
        Assert.Equal(newStudent.NationalId, created.NationalId);
        Assert.Equal("+905321112233", created.Phone);
        Assert.Single(created.Guardians);
        Assert.NotNull(created.LastSyncedFromRegistryAt);
        Assert.NotNull(await factory.Data.LatestEmailAsync(newStudent.Email!, "Hesabınız oluşturuldu"));

        // Değişen öğrenci güncellendi; diğerlerine dokunulmadı
        var updated = await factory.WithDbContextAsync(db => db.Students.AsNoTracking().SingleAsync(s => s.Id == changed.Id));
        Assert.Equal(3, updated.ClassYear);
        var stillPending = await factory.WithDbContextAsync(db => db.Students.AsNoTracking().SingleAsync(s => s.Id == pending.Id));
        Assert.Equal(RegistrationStatus.PendingApproval, stillPending.RegistrationStatus);

        // KVKK: aktarım bitince okuldan gelen ham veriler (TC dahil) silinir
        var payloadsLeft = await factory.WithDbContextAsync(db => db.StudentImportRows.CountAsync(r => r.ImportId == job.Id && r.Payload != null));
        Assert.Equal(0, payloadsLeft);
    }

    [Fact]
    public async Task RecordWithoutValidPhoneOrGuardians_IsCreatedWithIncompleteContactInfo()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var record = FakeSchoolRegistry.Record(department.Code) with { Phone = "123", Guardians = [] };
        factory.Registry.SetStudents(record);
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        var preview = await RunToReadyAsync(client);
        var row = Assert.Single(await GetRowsAsync(client, preview.Id, ""));
        Assert.Equal(ImportRowAction.Create, row.Action);
        Assert.Contains(row.Messages, m => m.Contains("Telefon numarası geçersiz", StringComparison.Ordinal));

        using var commit = await client.PostJsonAsync($"/api/v1/imports/{preview.Id}/commit", new CommitImportRequest(preview.Version));
        Assert.Equal(HttpStatusCode.Accepted, commit.StatusCode);
        await factory.ProcessImportsAsync();

        var applied = Assert.Single(await GetRowsAsync(client, preview.Id, ""));
        Assert.Equal(ImportRowOutcome.Applied, applied.Outcome);
        var student = await TestData.GetStudentAsync(applied.StudentId!.Value, client);
        Assert.Null(student.Contact.Phone);
        Assert.Empty(student.Contact.Guardians);
        Assert.False(student.Contact.IsComplete); // öğrenci ilk girişte tamamlayacak
    }

    [Fact]
    public async Task SecondImportWithSameData_FindsNothingToChange()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var record = FakeSchoolRegistry.Record(department.Code);
        factory.Registry.SetStudents(record);
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.Admin));

        var first = await RunToReadyAsync(client);
        Assert.Equal(1, first.Counts.Create);
        using var commit = await client.PostJsonAsync($"/api/v1/imports/{first.Id}/commit", new CommitImportRequest(first.Version));
        Assert.Equal(HttpStatusCode.Accepted, commit.StatusCode);
        await factory.ProcessImportsAsync();

        var second = await RunToReadyAsync(client);
        Assert.Equal(1, second.Counts.Unchanged);
        Assert.Equal(0, second.Counts.Create);
    }

    [Fact]
    public async Task OnlyOneImportCanRunAtATime_AndPendingCanBeCancelled()
    {
        factory.Registry.SetStudents();
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        using var first = await client.PostAsync(new Uri(StartUrl, UriKind.Relative), null);
        var job = await first.ReadAsync<ImportDto>();
        using var second = await client.PostAsync(new Uri(StartUrl, UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("import.in_progress", await second.ReadErrorCodeAsync());

        using var cancelled = await client.PostJsonAsync($"/api/v1/imports/{job.Id}/cancel", new CancelImportRequest(job.Version));
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal(ImportStatus.Cancelled, (await cancelled.ReadAsync<ImportDto>()).Status);
    }

    [Fact]
    public async Task ExpiredPreview_CannotBeCommitted()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        factory.Registry.SetStudents(FakeSchoolRegistry.Record(department.Code));
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));
        var preview = await RunToReadyAsync(client);

        await factory.WithDbContextAsync(db => db.StudentImports
            .Where(i => i.Id == preview.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1))));
        var current = await GetAsync(client, preview.Id);

        using var commit = await client.PostJsonAsync($"/api/v1/imports/{preview.Id}/commit", new CommitImportRequest(current.Version));
        Assert.Equal(HttpStatusCode.Conflict, commit.StatusCode);
        Assert.Equal("import.expired", await commit.ReadErrorCodeAsync());

        await factory.ProcessImportsAsync();
        Assert.Equal(ImportStatus.Expired, (await GetAsync(client, preview.Id)).Status);
    }

    [Fact]
    public async Task ChangesAfterPreview_AreDetectedAtCommit()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var record = FakeSchoolRegistry.Record(department.Code);
        factory.Registry.SetStudents(record);
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));
        var preview = await RunToReadyAsync(client);
        Assert.Equal(1, preview.Counts.Create);

        // Önizlemeden sonra aynı TC ile başka bir öğrenci kaydedildi
        await factory.Data.CreateStudentAsync(department.Id, nationalId: record.NationalId);

        using var commit = await client.PostJsonAsync($"/api/v1/imports/{preview.Id}/commit", new CommitImportRequest(preview.Version));
        Assert.Equal(HttpStatusCode.Accepted, commit.StatusCode);
        await factory.ProcessImportsAsync();

        var row = Assert.Single(await GetRowsAsync(client, preview.Id, ""));
        Assert.Equal(ImportRowAction.Conflict, row.Action);
        Assert.Equal(ImportRowOutcome.Skipped, row.Outcome);
    }

    [Fact]
    public async Task RegistryUnavailable_MarksImportFailedWithReason()
    {
        factory.Registry.SetStudents();
        factory.Registry.Unavailable = true;
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        using var started = await client.PostAsync(new Uri(StartUrl, UriKind.Relative), null);
        var job = await started.ReadAsync<ImportDto>();
        await factory.ProcessImportsAsync();
        factory.Registry.Unavailable = false;

        var failed = await GetAsync(client, job.Id);
        Assert.Equal(ImportStatus.Failed, failed.Status);
        Assert.Contains("bağlanılamadı", failed.FailureReason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Roles.Advisor)]
    [InlineData(Roles.Student)]
    public async Task OnlyStaffCanImport(string role)
    {
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(role));

        using var response = await client.PostAsync(new Uri(StartUrl, UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RegistryMatch_ComparesPendingRegistrationWithSchoolRecord()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var (_, pending) = await factory.Data.CreateStudentAsync(department.Id, approved: false);
        var (_, unknown) = await factory.Data.CreateStudentAsync(department.Id, approved: false);
        factory.Registry.SetStudents(FakeSchoolRegistry.RecordOf(pending, department.Code) with { ClassYear = 4 });
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        using var response = await client.GetAsync(new Uri($"/api/v1/students/{pending.Id}/registry-match", UriKind.Relative));
        var match = await response.ReadAsync<RegistryMatchDto>();
        Assert.True(match.Found);
        Assert.False(match.AllMatch);
        Assert.False(Assert.Single(match.Fields, f => f.Field == "classYear").Matches);
        Assert.True(Assert.Single(match.Fields, f => f.Field == "nationalId").Matches);

        using var notFound = await client.GetAsync(new Uri($"/api/v1/students/{unknown.Id}/registry-match", UriKind.Relative));
        Assert.False((await notFound.ReadAsync<RegistryMatchDto>()).Found);

        factory.Registry.Unavailable = true;
        using var unavailable = await client.GetAsync(new Uri($"/api/v1/students/{pending.Id}/registry-match", UriKind.Relative));
        factory.Registry.Unavailable = false;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Equal("registry.unavailable", await unavailable.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task MockRegistry_ProducesEveryKindOfRow()
    {
        // Deneme verisi BLM, EEM ve MAT bölüm kodlarını kullanır
        foreach (var code in new[] { "BLM", "EEM", "MAT" })
        {
            await EnsureDepartmentAsync(code);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var planner = scope.ServiceProvider.GetRequiredService<StudentImportPlanner>();
        var reference = await planner.LoadReferenceDataAsync(CancellationToken.None);

        var actions = new List<ImportRowAction>();
        var seen = new HashSet<string>();
        await foreach (var record in new MockSchoolRegistryClient().GetStudentsAsync(CancellationToken.None))
        {
            actions.Add(seen.Add(record.StudentNumber) ? (await planner.PlanAsync(record, reference, CancellationToken.None)).Action : ImportRowAction.Invalid);
        }

        // Test veritabanında demo öğrencileri yok: onlar da "yeni" görünür
        Assert.Equal(29, actions.Count);
        Assert.Equal(24, actions.Count(a => a == ImportRowAction.Create));
        Assert.Equal(4, actions.Count(a => a == ImportRowAction.Invalid));
        Assert.Equal(1, actions.Count(a => a == ImportRowAction.Ignored));
    }

    private async Task EnsureDepartmentAsync(string code)
    {
        await factory.WithDbContextAsync(async db =>
        {
            if (await db.Departments.AnyAsync(d => d.Code == code))
            {
                return 0;
            }

            var faculty = new Faculty($"Deneme Fakültesi {code}");
            db.Faculties.Add(faculty);
            db.Departments.Add(new Department(faculty.Id, $"Deneme Bölümü {code}", code));
            return await db.SaveChangesAsync();
        });
    }

    /// <summary>Aktarım başlatır ve önizleme hazır olana kadar işler.</summary>
    private async Task<ImportDto> RunToReadyAsync(HttpClient client)
    {
        using var started = await client.PostAsync(new Uri(StartUrl, UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var job = await started.ReadAsync<ImportDto>();
        await factory.ProcessImportsAsync();
        var ready = await GetAsync(client, job.Id);
        Assert.Equal(ImportStatus.Ready, ready.Status);
        return ready;
    }

    private static async Task<ImportDto> GetAsync(HttpClient client, Guid id)
    {
        using var response = await client.GetAsync(new Uri($"/api/v1/imports/{id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<ImportDto>();
    }

    private static async Task<IReadOnlyList<ImportRowDto>> GetRowsAsync(HttpClient client, Guid id, string query)
    {
        using var response = await client.GetAsync(new Uri($"/api/v1/imports/{id}/rows?pageSize=100&{query}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.ReadAsync<PagedResult<ImportRowDto>>()).Items;
    }
}
