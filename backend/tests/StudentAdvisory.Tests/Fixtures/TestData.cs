using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Email;

namespace StudentAdvisory.Tests.Fixtures;

/// <summary>Testler için hızlıca veri oluşturur. Her çağrı benzersiz değerler (TC, numara, e-posta) üretir.</summary>
public sealed partial class TestData(ApiFactory factory)
{
    public static string NewNationalId() =>
        TurkishNationalId.Complete(RandomNumberGenerator.GetInt32(100_000_000, 1_000_000_000).ToString(System.Globalization.CultureInfo.InvariantCulture));

    public static string NewStudentNumber() =>
        RandomNumberGenerator.GetInt32(10_000_000, 100_000_000).ToString(System.Globalization.CultureInfo.InvariantCulture);

    public async Task<Department> CreateDepartmentAsync(bool active = true)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var faculty = new Faculty($"Test Fakültesi {suffix}");
        var department = new Department(faculty.Id, $"Test Bölümü {suffix}", $"T{suffix}");
        department.SetActive(active);
        await factory.WithDbContextAsync(db =>
        {
            db.Faculties.Add(faculty);
            db.Departments.Add(department);
            return db.SaveChangesAsync();
        });
        return department;
    }

    public async Task<(TestUser User, Advisor Advisor)> CreateAdvisorAsync(Guid? departmentId = null, bool isActive = true)
    {
        departmentId ??= (await CreateDepartmentAsync()).Id;
        var user = await factory.CreateUserAsync(Roles.Advisor, isActive: isActive);
        var advisor = new Advisor(user.Id, user.Email, AcademicTitle.AssistantProfessor, "Test", "Danışman", departmentId.Value);
        advisor.UpdateContactInfo("+903120000000", "A Blok 101", "Pazartesi 10:00-12:00");
        await factory.WithDbContextAsync(db =>
        {
            db.Advisors.Add(advisor);
            return db.SaveChangesAsync();
        });
        return (user, advisor);
    }

    /// <summary>Öğrenci hesabı ve kaydı oluşturur; istenirse danışman atar.</summary>
    public async Task<(TestUser User, Student Student)> CreateStudentAsync(
        Guid? departmentId = null,
        bool approved = true,
        Guid? advisorId = null,
        bool emailConfirmed = true,
        string firstName = "Test",
        string lastName = "Öğrenci",
        string? nationalId = null)
    {
        departmentId ??= (await CreateDepartmentAsync()).Id;
        var user = await factory.CreateUserAsync(Roles.Student, emailConfirmed: emailConfirmed);
        var personal = new PersonalDetails(firstName, lastName, nationalId ?? NewNationalId(), new DateOnly(2005, 5, 20), "Ankara", Gender.Female, "TR");
        var school = new SchoolDetails(NewStudentNumber(), departmentId.Value, 2, new DateOnly(2024, 9, 16));
        var contact = new ContactDetails("+905551112233", "Ankara", "Çankaya", "Test Sokak No: 1", "06000");
        GuardianDetails[] guardians = [new(GuardianRelationship.Mother, "Veli Test", "+905321112233", "veli@test.local", IsEmergencyContact: true)];

        var now = DateTimeOffset.UtcNow;
        var student = approved
            ? Student.CreateApproved(user.Id, user.Email, personal, school, contact, guardians, user.Id, now)
            : Student.Register(user.Id, user.Email, personal, school, contact, guardians, ApiFactory.KvkkVersion, now);

        await factory.WithDbContextAsync(db =>
        {
            db.Students.Add(student);
            if (advisorId is { } id)
            {
                db.AdvisorAssignments.Add(new AdvisorAssignment(student.Id, id, user.Id, now, "Test ataması"));
            }

            return db.SaveChangesAsync();
        });

        return (user, student);
    }

    public static Task<StudentDetailDto> GetStudentAsync(Guid studentId, HttpClient staffClient) => GetAsync<StudentDetailDto>(staffClient, $"/api/v1/students/{studentId}");

    /// <summary>Kuyruktaki (outbox) son e-posta; konu filtresiyle.</summary>
    public Task<OutboxEmail> LatestEmailAsync(string to, string subjectContains) =>
        factory.WithDbContextAsync(db => db.OutboxEmails.AsNoTracking()
            .Where(e => e.To == to && e.Subject.Contains(subjectContains))
            .OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id)
            .FirstAsync());

    public Task<int> CountEmailsAsync(string to) =>
        factory.WithDbContextAsync(db => db.OutboxEmails.CountAsync(e => e.To == to));

    /// <summary>E-postadaki bağlantıdan kullanıcı kimliğini ve token'ı çıkarır.</summary>
    public static (Guid UserId, string Token) ParseLink(OutboxEmail email)
    {
        ArgumentNullException.ThrowIfNull(email);
        var match = LinkPattern().Match(email.TextBody);
        Assert.True(match.Success, "E-postada bağlantı bulunamadı.");
        return (Guid.Parse(match.Groups["userId"].Value), match.Groups["token"].Value);
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(new Uri(url, UriKind.Relative));
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<T>();
    }

    [GeneratedRegex(@"userId=(?<userId>[0-9a-fA-F\-]{36})&token=(?<token>[A-Za-z0-9_\-]+)")]
    private static partial Regex LinkPattern();
}
