using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudentAdvisory.Application.Registration;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Identity;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Registration;

/// <summary>
/// Başkasının TC'si / öğrenci numarasıyla açılıp e-postası hiç doğrulanmayan kayıt, gerçek öğrencinin kaydını
/// sonsuza kadar engelleyememeli. Ama temizlik yalnızca doğrulanmamış öz kayıtları silmeli, başka hiçbir hesabı değil.
/// </summary>
[Collection(ApiTestGroup.Name)]
public class UnconfirmedRegistrationCleanupTests(ApiFactory factory)
{
    private const string RegisterUrl = "/api/v1/registrations";

    [Fact]
    public async Task ExpiredUnconfirmedRegistration_IsDeleted_AndSameNationalIdCanRegisterAgain()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var request = Requests.Registration(department.Id);
        using var client = factory.CreateApiClient();
        using var registered = await client.PostJsonAsync(RegisterUrl, request);
        var registration = await registered.ReadAsync<RegistrationResponse>();
        var userId = await UserIdOfStudentAsync(registration.StudentId);

        // Süresi dolmadan aynı TC ile kayıt engellenir
        using var blocked = await client.PostJsonAsync(RegisterUrl, request);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);

        await AgeAccountAsync(userId, days: 8);
        await RunCleanupAsync();

        Assert.False(await factory.WithDbContextAsync(db => db.Students.AnyAsync(s => s.Id == registration.StudentId)));
        Assert.False(await factory.WithDbContextAsync(db => db.Users.AnyAsync(u => u.Id == userId)));
        Assert.False(await factory.WithDbContextAsync(db => db.StudentGuardians.AnyAsync(g => g.StudentId == registration.StudentId)));

        // Silme nedeniyle birlikte loglanır; işlemi yapan bir kişi yoktur (sistem)
        var log = await factory.WithDbContextAsync(db => db.AuditLogs.SingleAsync(l =>
            l.Action == AuditActions.UnconfirmedRegistrationDeleted && l.SubjectStudentId == registration.StudentId));
        Assert.Null(log.UserId);
        Assert.True(await factory.WithDbContextAsync(db => db.AuditLogs.AnyAsync(l =>
            l.Category == AuditCategory.DataChange && l.Action == AuditActions.Deleted && l.RecordId == registration.StudentId.ToString())));

        // Gerçek öğrenci artık aynı TC, öğrenci numarası ve e-postayla kayıt olabilir
        using var again = await client.PostJsonAsync(RegisterUrl, request);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task Cleanup_KeepsRecentConfirmedApprovedAndStaffCreatedAccounts()
    {
        var department = await factory.Data.CreateDepartmentAsync();

        // 1) Yeni (süresi dolmamış) doğrulanmamış kayıt
        using var client = factory.CreateApiClient();
        using var registered = await client.PostJsonAsync(RegisterUrl, Requests.Registration(department.Id));
        var recent = (await registered.ReadAsync<RegistrationResponse>()).StudentId;

        // 2) E-postası doğrulanmış, onay bekleyen eski kayıt
        var (confirmedUser, confirmed) = await factory.Data.CreateStudentAsync(department.Id, approved: false, emailConfirmed: true);
        await AgeAccountAsync(confirmedUser.Id, days: 30);

        // 3) Onaylanmış ama e-postası doğrulanmamış eski kayıt
        var (approvedUser, approved) = await factory.Data.CreateStudentAsync(department.Id, approved: true, emailConfirmed: false);
        await AgeAccountAsync(approvedUser.Id, days: 30);

        // 4) Öğrenci İşleri'nin / okul aktarımının açtığı şifresiz hesap (öğrenci henüz giriş yapmamış)
        var (staffCreatedUser, staffCreated) = await factory.Data.CreateStudentAsync(department.Id, approved: false, emailConfirmed: false);
        await factory.WithDbContextAsync(db => db.Users.Where(u => u.Id == staffCreatedUser.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PasswordHash, (string?)null)));
        await AgeAccountAsync(staffCreatedUser.Id, days: 30);

        // 5) Davet bağlantısını henüz açmamış personel hesabı
        var staff = await factory.CreateUserAsync(Domain.Common.Roles.SchoolOfficial, emailConfirmed: false);
        await AgeAccountAsync(staff.Id, days: 30);

        await RunCleanupAsync();

        foreach (var studentId in new[] { recent, confirmed.Id, approved.Id, staffCreated.Id })
        {
            Assert.True(await factory.WithDbContextAsync(db => db.Students.AnyAsync(s => s.Id == studentId)));
        }

        Assert.True(await factory.WithDbContextAsync(db => db.Users.AnyAsync(u => u.Id == staff.Id)));
    }

    private Task<Guid> UserIdOfStudentAsync(Guid studentId) =>
        factory.WithDbContextAsync(db => db.Students.Where(s => s.Id == studentId).Select(s => s.UserId).SingleAsync());

    private Task<int> AgeAccountAsync(Guid userId, int days) =>
        factory.WithDbContextAsync(db => db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.CreatedAt, DateTimeOffset.UtcNow.AddDays(-days))));

    private async Task RunCleanupAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<UnconfirmedRegistrationCleaner>().DeleteExpiredAsync(CancellationToken.None);
    }
}
