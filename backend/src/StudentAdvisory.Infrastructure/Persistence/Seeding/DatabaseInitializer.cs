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

        if (await db.Faculties.AnyAsync(cancellationToken))
        {
            return;
        }

        LogDemoDataSeeding(logger);
        var now = timeProvider.GetUtcNow();

        // --- Fakülteler ve bölümler ---
        var engineering = new Faculty("Mühendislik Fakültesi");
        var science = new Faculty("Fen Fakültesi");
        db.Faculties.AddRange(engineering, science);
        var computer = new Department(engineering.Id, "Bilgisayar Mühendisliği", "BLM");
        var electrical = new Department(engineering.Id, "Elektrik-Elektronik Mühendisliği", "EEM");
        var mathematics = new Department(science.Id, "Matematik", "MAT");
        db.Departments.AddRange(computer, electrical, mathematics);
        await db.SaveChangesAsync(cancellationToken);

        // --- Hesaplar (UserManager kendi içinde kaydeder) ---
        var official = await CreateUserAsync("yetkili@demo.local", "Zeynep Kaya", password, Roles.SchoolOfficial);
        var advisorUser1 = await CreateUserAsync("danisman1@demo.local", "Dr. Öğr. Üyesi Ayşe Yılmaz", password, Roles.Advisor);
        var advisorUser2 = await CreateUserAsync("danisman2@demo.local", "Doç. Dr. Mehmet Demir", password, Roles.Advisor);

        var advisor1 = new Advisor(advisorUser1.Id, "danisman1@demo.local", AcademicTitle.AssistantProfessor, "Ayşe", "Yılmaz", computer.Id);
        advisor1.UpdateContactInfo("+903122000101", "Mühendislik Fakültesi B Blok, 214", "Salı 14:00-16:00, Perşembe 10:00-12:00");
        var advisor2 = new Advisor(advisorUser2.Id, "danisman2@demo.local", AcademicTitle.AssociateProfessor, "Mehmet", "Demir", electrical.Id);
        advisor2.UpdateContactInfo("+903122000102", "Mühendislik Fakültesi C Blok, 108", "Çarşamba 13:00-15:00");
        db.Advisors.AddRange(advisor1, advisor2);

        // --- Öğrenciler: üçü onaylı ve danışmanı atanmış, biri onay bekliyor ---
        var demoStudents = new[]
        {
            new DemoStudent("ogrenci1@demo.local", "2024001", "Ali", "Çelik", Gender.Male, computer, advisor1, "Hasan Çelik", GuardianRelationship.Father),
            new DemoStudent("ogrenci2@demo.local", "2024002", "Elif", "Şahin", Gender.Female, computer, advisor1, "Fatma Şahin", GuardianRelationship.Mother),
            new DemoStudent("ogrenci3@demo.local", "2024003", "Can", "Öztürk", Gender.Male, electrical, advisor2, "Leyla Öztürk", GuardianRelationship.Mother),
            new DemoStudent("ogrenci4@demo.local", "2025004", "Deniz", "Arslan", Gender.Female, mathematics, null, "Murat Arslan", GuardianRelationship.Father),
        };

        var index = 0;
        foreach (var demo in demoStudents)
        {
            index++;
            var user = await CreateUserAsync(demo.Email, $"{demo.FirstName} {demo.LastName}", password, Roles.Student);
            var personal = new PersonalDetails(
                demo.FirstName,
                demo.LastName,
                TurkishNationalId.Complete($"10000000{index}"),
                new DateOnly(2005, 3, index),
                "Ankara",
                demo.Gender,
                "TR");
            var school = new SchoolDetails(demo.Number, demo.Department.Id, demo.Advisor is null ? 1 : 2, new DateOnly(demo.Advisor is null ? 2025 : 2024, 9, 16));
            var contact = new ContactDetails($"+90555000000{index}", "Ankara", "Çankaya", "Atatürk Bulvarı No: 1", "06420");
            GuardianDetails[] guardians =
            [
                new(demo.GuardianRelationship, demo.GuardianName, $"+90532000000{index}", $"veli{index}@demo.local", IsEmergencyContact: true),
            ];

            if (demo.Advisor is null)
            {
                db.Students.Add(Student.Register(user.Id, demo.Email, personal, school, contact, guardians, "2026-10", now));
                continue;
            }

            var student = Student.CreateApproved(user.Id, demo.Email, personal, school, contact, guardians, official.Id, now);
            db.Students.Add(student);
            db.AdvisorAssignments.Add(new AdvisorAssignment(student.Id, demo.Advisor.Id, official.Id, now, "Demo verisi"));
        }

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

    private sealed record DemoStudent(
        string Email,
        string Number,
        string FirstName,
        string LastName,
        Gender Gender,
        Department Department,
        Advisor? Advisor,
        string GuardianName,
        GuardianRelationship GuardianRelationship);
}
