using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Identity;

namespace StudentAdvisory.Infrastructure.Persistence.Seeding;

/// <summary>
/// Uygulama açılırken çalışır: bekleyen migration'ları uygular, rolleri ve ilk Admin hesabını oluşturur,
/// istenirse demo verisini yükler. Tüm adımlar tekrar çalıştırılabilir (var olanı yeniden oluşturmaz).
/// </summary>
public sealed partial class DatabaseInitializer(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IOptions<SeedOptions> seedOptions,
    TimeProvider timeProvider,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);
        await SeedRolesAsync();
        await SeedAdminAsync();

        if (seedOptions.Value.DemoData)
        {
            await SeedDemoDataAsync(cancellationToken);
        }
    }

    private async Task SeedRolesAsync()
    {
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole<Guid>(role) { Id = Guid.CreateVersion7() }), $"'{role}' rolü");
            }
        }
    }

    private async Task SeedAdminAsync()
    {
        var options = seedOptions.Value;
        if (string.IsNullOrWhiteSpace(options.AdminEmail) || string.IsNullOrWhiteSpace(options.AdminPassword))
        {
            return;
        }

        if ((await userManager.GetUsersInRoleAsync(Roles.Admin)).Count > 0)
        {
            return;
        }

        var admin = await CreateUserAsync(options.AdminEmail, options.AdminFullName, options.AdminPassword, Roles.Admin, mustChangePassword: true);
        LogAdminCreated(logger, admin.Id);
    }

    private async Task SeedDemoDataAsync(CancellationToken cancellationToken)
    {
        var password = seedOptions.Value.DemoPassword;
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Seed:DemoData açıkken Seed:DemoPassword da tanımlanmalı.");
        }

        if (await db.Departments.AnyAsync(cancellationToken))
        {
            return;
        }

        LogDemoDataSeeding(logger);

        var computerEngineering = new Department("Bilgisayar Mühendisliği");
        var electricalEngineering = new Department("Elektrik-Elektronik Mühendisliği");
        db.Departments.AddRange(computerEngineering, electricalEngineering);
        await db.SaveChangesAsync(cancellationToken);

        // Önce giriş hesapları (UserManager kendi içinde kaydeder), sonra okul kayıtları
        var official = await CreateUserAsync("yetkili@demo.local", "Zeynep Kaya", password, Roles.SchoolOfficial);
        var advisorUser1 = await CreateUserAsync("danisman1@demo.local", "Ayşe Yılmaz", password, Roles.Advisor);
        var advisorUser2 = await CreateUserAsync("danisman2@demo.local", "Mehmet Demir", password, Roles.Advisor);

        var advisor1 = new Advisor(advisorUser1.Id, "Dr. Öğr. Üyesi", "Ayşe", "Yılmaz", computerEngineering.Id);
        var advisor2 = new Advisor(advisorUser2.Id, "Doç. Dr.", "Mehmet", "Demir", electricalEngineering.Id);

        var demoStudents = new[]
        {
            (Email: "ogrenci1@demo.local", Number: "2024001", FirstName: "Ali", LastName: "Çelik", Department: computerEngineering, Advisor: advisor1),
            (Email: "ogrenci2@demo.local", Number: "2024002", FirstName: "Elif", LastName: "Şahin", Department: computerEngineering, Advisor: advisor1),
            (Email: "ogrenci3@demo.local", Number: "2024003", FirstName: "Can", LastName: "Öztürk", Department: electricalEngineering, Advisor: advisor2),
        };

        var students = new List<(Student Student, Advisor Advisor)>();
        foreach (var demo in demoStudents)
        {
            var user = await CreateUserAsync(demo.Email, $"{demo.FirstName} {demo.LastName}", password, Roles.Student);
            var student = new Student(user.Id, demo.Number, demo.FirstName, demo.LastName, demo.Department.Id, classYear: 2, new DateOnly(2024, 9, 16));
            student.UpdatePersonalInfo(demo.FirstName, demo.LastName, nationalId: "1000000" + demo.Number[^4..], new DateOnly(2005, 5, 20));
            student.UpdateContactInfo("0555 000 00 00", "Ankara", demo.Email);
            students.Add((student, demo.Advisor));
        }

        db.Advisors.AddRange(advisor1, advisor2);
        db.Students.AddRange(students.Select(s => s.Student));

        var now = timeProvider.GetUtcNow();
        db.AdvisorAssignments.AddRange(students.Select(s =>
            new AdvisorAssignment(s.Student.Id, s.Advisor.Id, official.Id, now, "Demo verisi")));

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<ApplicationUser> CreateUserAsync(string email, string fullName, string password, string role, bool mustChangePassword = false)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            MustChangePassword = mustChangePassword,
        };

        EnsureSucceeded(await userManager.CreateAsync(user, password), $"'{email}' hesabı");
        EnsureSucceeded(await userManager.AddToRoleAsync(user, role), $"'{email}' hesabının rolü");
        return user;
    }

    private static void EnsureSucceeded(IdentityResult result, string what)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join(" ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"{what} oluşturulamadı: {errors}");
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "İlk Admin hesabı oluşturuldu ({UserId}). İlk girişte şifre değiştirilmeli.")]
    private static partial void LogAdminCreated(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo verisi yükleniyor. Bu ayar canlı ortamda kapalı olmalı.")]
    private static partial void LogDemoDataSeeding(ILogger logger);
}
