using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Identity;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Persistence;

[Collection(ApiTestGroup.Name)]
public class DatabaseTests(ApiFactory factory)
{
    [Fact]
    public async Task Startup_SeedsAllRolesAndInitialAdminWhoMustChangePassword()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var roleNames = await roleManager.Roles.Select(r => r.Name).ToListAsync();
        Assert.Equal(Roles.All.Order(), roleNames.Order());

        var admin = await userManager.FindByEmailAsync(ApiFactory.AdminEmail);
        Assert.NotNull(admin);
        Assert.True(admin.MustChangePassword);
        Assert.Equal([Roles.Admin], await userManager.GetRolesAsync(admin));
    }

    [Fact]
    public async Task SensitiveFields_AreEncryptedInDatabase_AndDecryptedWhenRead()
    {
        const string noteContent = "Görüşme: öğrenci ders seçimi için yönlendirildi.";
        var nationalId = TestData.NewNationalId();
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id, nationalId: nationalId);

        var note = new AdvisorNote(student.Id, advisor.Id, NoteType.Meeting, new DateOnly(2026, 10, 1), "Ders seçimi görüşmesi", noteContent);
        await factory.WithDbContextAsync(db =>
        {
            db.AdvisorNotes.Add(note);
            return db.SaveChangesAsync();
        });

        // Veritabanında ham hâli okunamaz
        var raw = await factory.WithDbContextAsync(db => db.Database
            .SqlQuery<RawStudentRow>($"SELECT \"NationalId\", \"NationalIdHash\" FROM \"Students\" WHERE \"Id\" = {student.Id}")
            .SingleAsync());
        var rawContent = await factory.WithDbContextAsync(db => db.Database
            .SqlQuery<string>($"SELECT \"Content\" || \"Subject\" AS \"Value\" FROM \"AdvisorNotes\" WHERE \"Id\" = {note.Id}")
            .SingleAsync());
        Assert.StartsWith("v1:", raw.NationalId, StringComparison.Ordinal);
        Assert.DoesNotContain(nationalId, raw.NationalId, StringComparison.Ordinal);
        Assert.DoesNotContain("öğrenci", rawContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Ders seçimi", rawContent, StringComparison.Ordinal);

        // Arama özeti (blind index) doldurulmuş ve TC'nin kendisini içermiyor
        await using var scope = factory.Services.CreateAsyncScope();
        var index = scope.ServiceProvider.GetRequiredService<INationalIdIndex>();
        Assert.Equal(index.Compute(nationalId), raw.NationalIdHash);
        Assert.DoesNotContain(nationalId, raw.NationalIdHash, StringComparison.Ordinal);

        // Uygulama üzerinden okununca otomatik çözülür
        var loadedStudent = await factory.WithDbContextAsync(db => db.Students.AsNoTracking().SingleAsync(s => s.Id == student.Id));
        var loadedNote = await factory.WithDbContextAsync(db => db.AdvisorNotes.AsNoTracking().SingleAsync(n => n.Id == note.Id));
        Assert.Equal(nationalId, loadedStudent.NationalId);
        Assert.Equal(noteContent, loadedNote.Content);
    }

    [Fact]
    public async Task SameNationalIdTwice_IsRejectedByDatabaseEvenThoughEncrypted()
    {
        var nationalId = TestData.NewNationalId();
        await factory.Data.CreateStudentAsync(nationalId: nationalId);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => factory.Data.CreateStudentAsync(nationalId: nationalId));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Fact]
    public async Task Student_CannotHaveTwoActiveAdvisorAssignments()
    {
        var (_, firstAdvisor) = await factory.Data.CreateAdvisorAsync();
        var (_, secondAdvisor) = await factory.Data.CreateAdvisorAsync(firstAdvisor.DepartmentId);
        var (studentUser, student) = await factory.Data.CreateStudentAsync(firstAdvisor.DepartmentId, advisorId: firstAdvisor.Id);

        // Mevcut atama kapatılmadan ikinci aktif atama veritabanı tarafından reddedilir
        var duplicate = new AdvisorAssignment(student.Id, secondAdvisor.Id, studentUser.Id, DateTimeOffset.UtcNow, "Hatalı aktarma");
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => factory.WithDbContextAsync(db =>
        {
            db.AdvisorAssignments.Add(duplicate);
            return db.SaveChangesAsync();
        }));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Fact]
    public async Task ConcurrentUpdates_SecondSaveIsRejected()
    {
        var (_, student) = await factory.Data.CreateStudentAsync();

        // İki kişi aynı kaydı aynı anda açıp düzenliyor
        await using var scope1 = factory.Services.CreateAsyncScope();
        await using var scope2 = factory.Services.CreateAsyncScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<StudentAdvisory.Infrastructure.Persistence.AppDbContext>();
        var db2 = scope2.ServiceProvider.GetRequiredService<StudentAdvisory.Infrastructure.Persistence.AppDbContext>();
        var copy1 = await db1.Students.SingleAsync(s => s.Id == student.Id);
        var copy2 = await db2.Students.SingleAsync(s => s.Id == student.Id);

        copy1.UpdateContactInfo(new ContactDetails("+905550000001", "Ankara", null, null, null));
        await db1.SaveChangesAsync();

        // İkinci kişi eski sürüm üzerinden kaydetmeye çalışıyor: ilkinin değişikliği ezilmez
        copy2.UpdateContactInfo(new ContactDetails("+905550000002", "İzmir", null, null, null));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db2.SaveChangesAsync());
    }

    [Fact]
    public async Task SavingEntity_FillsTimestampsAutomatically()
    {
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        var (_, student) = await factory.Data.CreateStudentAsync();

        var loaded = await factory.WithDbContextAsync(db => db.Students.AsNoTracking().SingleAsync(s => s.Id == student.Id));
        Assert.True(loaded.CreatedAt > before);
        Assert.Equal(loaded.CreatedAt, loaded.UpdatedAt);
    }

    private sealed record RawStudentRow(string NationalId, string NationalIdHash);
}
