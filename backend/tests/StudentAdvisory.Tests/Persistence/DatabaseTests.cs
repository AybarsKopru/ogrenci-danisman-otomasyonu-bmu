using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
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
        const string nationalId = "12345678901";
        const string noteContent = "Görüşme: öğrenci ders seçimi için yönlendirildi.";
        var (student, advisor) = await CreateStudentWithAdvisorAsync();

        student.UpdatePersonalInfo(student.FirstName, student.LastName, nationalId, new DateOnly(2005, 1, 1));
        var note = new AdvisorNote(student.Id, advisor.Id, NoteType.Meeting, new DateOnly(2026, 10, 1), noteContent);
        await factory.WithDbContextAsync(async db =>
        {
            db.Students.Update(student);
            db.AdvisorNotes.Add(note);
            return await db.SaveChangesAsync();
        });

        // Veritabanında ham hâli okunamaz
        var rawNationalId = await factory.WithDbContextAsync(db => db.Database
            .SqlQuery<string>($"SELECT \"NationalId\" AS \"Value\" FROM \"Students\" WHERE \"Id\" = {student.Id}")
            .SingleAsync());
        var rawContent = await factory.WithDbContextAsync(db => db.Database
            .SqlQuery<string>($"SELECT \"Content\" AS \"Value\" FROM \"AdvisorNotes\" WHERE \"Id\" = {note.Id}")
            .SingleAsync());
        Assert.StartsWith("v1:", rawNationalId, StringComparison.Ordinal);
        Assert.DoesNotContain(nationalId, rawNationalId, StringComparison.Ordinal);
        Assert.DoesNotContain("öğrenci", rawContent, StringComparison.Ordinal);

        // Uygulama üzerinden okununca otomatik çözülür
        var loadedStudent = await factory.WithDbContextAsync(db => db.Students.AsNoTracking().SingleAsync(s => s.Id == student.Id));
        var loadedNote = await factory.WithDbContextAsync(db => db.AdvisorNotes.AsNoTracking().SingleAsync(n => n.Id == note.Id));
        Assert.Equal(nationalId, loadedStudent.NationalId);
        Assert.Equal(noteContent, loadedNote.Content);
    }

    [Fact]
    public async Task Student_CannotHaveTwoActiveAdvisorAssignments()
    {
        var (student, firstAdvisor) = await CreateStudentWithAdvisorAsync();
        var secondAdvisor = await CreateAdvisorAsync(student.DepartmentId);
        var assignedBy = await factory.CreateUserAsync(Roles.SchoolOfficial);
        var first = new AdvisorAssignment(student.Id, firstAdvisor.Id, assignedBy.Id, DateTimeOffset.UtcNow, "İlk atama");
        await SaveAsync(first);

        // Mevcut atama kapatılmadan ikinci aktif atama veritabanı tarafından reddedilir
        var duplicate = new AdvisorAssignment(student.Id, secondAdvisor.Id, assignedBy.Id, DateTimeOffset.UtcNow, "Hatalı aktarma");
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(duplicate));
        var postgresError = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgresError.SqlState);

        // Doğru aktarma: önce mevcut atama kapatılır, sonra yenisi açılır
        await factory.WithDbContextAsync(async db =>
        {
            var active = await db.AdvisorAssignments.SingleAsync(a => a.StudentId == student.Id && a.EndedAt == null);
            active.End(DateTimeOffset.UtcNow);
            db.AdvisorAssignments.Add(new AdvisorAssignment(student.Id, secondAdvisor.Id, assignedBy.Id, DateTimeOffset.UtcNow, "Aktarma"));
            return await db.SaveChangesAsync();
        });

        var history = await factory.WithDbContextAsync(db => db.AdvisorAssignments
            .Where(a => a.StudentId == student.Id)
            .OrderBy(a => a.StartedAt)
            .ToListAsync());
        Assert.Equal(2, history.Count);
        Assert.NotNull(history[0].EndedAt);
        Assert.Null(history[1].EndedAt);
        Assert.Equal(secondAdvisor.Id, history[1].AdvisorId);
    }

    [Fact]
    public async Task SavingEntity_FillsTimestampsAutomatically()
    {
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        var (student, _) = await CreateStudentWithAdvisorAsync();

        var loaded = await factory.WithDbContextAsync(db => db.Students.AsNoTracking().SingleAsync(s => s.Id == student.Id));
        Assert.True(loaded.CreatedAt > before);
        Assert.Equal(loaded.CreatedAt, loaded.UpdatedAt);
    }

    private async Task<(Student Student, Advisor Advisor)> CreateStudentWithAdvisorAsync()
    {
        var department = new Department($"Test Bölümü {Guid.NewGuid():N}");
        await SaveAsync(department);

        var advisor = await CreateAdvisorAsync(department.Id);
        var studentUser = await factory.CreateUserAsync(Roles.Student);
        var student = new Student(studentUser.Id, Guid.NewGuid().ToString("N")[..10], "Test", "Öğrenci", department.Id, 1, new DateOnly(2025, 9, 15));
        await SaveAsync(student);

        return (student, advisor);
    }

    private async Task<Advisor> CreateAdvisorAsync(Guid departmentId)
    {
        var advisorUser = await factory.CreateUserAsync(Roles.Advisor);
        var advisor = new Advisor(advisorUser.Id, "Dr.", "Test", "Danışman", departmentId);
        await SaveAsync(advisor);
        return advisor;
    }

    private Task<int> SaveAsync(object entity) => factory.WithDbContextAsync(db =>
    {
        db.Add(entity);
        return db.SaveChangesAsync();
    });
}
