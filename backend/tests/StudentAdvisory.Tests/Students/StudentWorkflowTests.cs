using System.Net;
using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Students;

/// <summary>Kayıt onayı/reddi, öğrencinin kendi güncellemeleri, akademik durum ve Öğrenci İşleri'nin kayıt açması.</summary>
[Collection(ApiTestGroup.Name)]
public class StudentWorkflowTests(ApiFactory factory)
{
    [Fact]
    public async Task Official_ApprovesPendingRegistrationWithAdvisor_StudentIsNotified()
    {
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        var (studentUser, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, approved: false);
        using var officialClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));
        var pending = await TestData.GetStudentAsync(student.Id, officialClient);

        using var response = await officialClient.PostJsonAsync(
            $"/api/v1/students/{student.Id}/approve", new ApproveStudentRequest(advisor.Id, pending.Version));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var approved = await response.ReadAsync<StudentDetailDto>();
        Assert.Equal(RegistrationStatus.Approved, approved.Registration.Status);
        Assert.NotNull(approved.Registration.ReviewedAt);
        Assert.Equal(advisor.Id, approved.CurrentAdvisor?.Id);
        Assert.NotNull(await factory.Data.LatestEmailAsync(studentUser.Email, "onaylandı"));
        Assert.NotNull(await factory.Data.LatestEmailAsync(studentUser.Email, "Danışmanınız atandı"));
    }

    [Fact]
    public async Task Approve_WhenEmailNotConfirmed_IsRejected()
    {
        var (_, student) = await factory.Data.CreateStudentAsync(approved: false, emailConfirmed: false);
        using var officialClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));
        var pending = await TestData.GetStudentAsync(student.Id, officialClient);

        using var response = await officialClient.PostJsonAsync($"/api/v1/students/{student.Id}/approve", new ApproveStudentRequest(null, pending.Version));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("student.email_not_confirmed", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task Reject_ThenStudentFixesAndResubmits()
    {
        var (studentUser, student) = await factory.Data.CreateStudentAsync(approved: false);
        using var officialClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));
        using var studentClient = await factory.CreateClientForAsync(studentUser);
        var pending = await TestData.GetStudentAsync(student.Id, officialClient);

        // 1) Öğrenci İşleri gerekçeyle reddeder
        using var rejected = await officialClient.PostJsonAsync(
            $"/api/v1/students/{student.Id}/reject", new RejectStudentRequest("Öğrenci numarası sistemdeki kayıtla uyuşmuyor.", pending.Version));
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        Assert.Equal(RegistrationStatus.Rejected, (await rejected.ReadAsync<StudentDetailDto>()).Registration.Status);
        Assert.NotNull(await factory.Data.LatestEmailAsync(studentUser.Email, "düzeltme"));

        // 2) Öğrenci gerekçeyi görür ve kimlik/okul bilgilerini düzeltir (onaydan önce serbest)
        var mine = await GetMineAsync(studentClient);
        Assert.Equal("Öğrenci numarası sistemdeki kayıtla uyuşmuyor.", mine.Registration.RejectionReason);
        var fixedSchool = Requests.School(mine.School.Department.Id);
        using var updated = await studentClient.PutJsonAsync(
            "/api/v1/me/student/registration",
            new UpdateMyRegistrationRequest(Requests.Personal(mine.Personal.NationalId, "Yeni", "Ad"), fixedSchool, mine.Version));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var afterUpdate = await updated.ReadAsync<StudentDetailDto>();
        Assert.Equal(fixedSchool.StudentNumber, afterUpdate.School.StudentNumber);

        // 3) Tekrar onaya gönderir
        using var resubmitted = await studentClient.PostJsonAsync("/api/v1/me/student/resubmit", new ResubmitRegistrationRequest(afterUpdate.Version));
        Assert.Equal(HttpStatusCode.OK, resubmitted.StatusCode);
        Assert.Equal(RegistrationStatus.PendingApproval, (await resubmitted.ReadAsync<StudentDetailDto>()).Registration.Status);
    }

    [Fact]
    public async Task Reject_WithoutProperReason_Returns400()
    {
        var (_, student) = await factory.Data.CreateStudentAsync(approved: false);
        using var officialClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));

        using var response = await officialClient.PostJsonAsync($"/api/v1/students/{student.Id}/reject", new RejectStudentRequest("kısa", 0));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadValidationErrorsAsync()).ContainsKey("reason"));
    }

    [Fact]
    public async Task ApprovedStudent_CanUpdateContactAndGuardians_ButNotIdentity()
    {
        var (studentUser, _) = await factory.Data.CreateStudentAsync();
        using var client = await factory.CreateClientForAsync(studentUser);
        var mine = await GetMineAsync(client);

        // İletişim ve veli bilgileri: serbest
        var newContact = new ContactInfoInput(
            "+90 (544) 999 88 77",
            new AddressInput("Eskişehir", "Tepebaşı", "Yeni adres", "26000"),
            [
                new GuardianInput(GuardianRelationship.Mother, "Anne Yeni", "05321110000", "anne@test.local", true),
                new GuardianInput(GuardianRelationship.Father, "Baba Yeni", "05321110001", null, false),
            ]);
        using var contactUpdate = await client.PutJsonAsync("/api/v1/me/student/contact", new UpdateMyContactRequest(newContact, mine.Version));
        Assert.Equal(HttpStatusCode.OK, contactUpdate.StatusCode);
        var updated = await contactUpdate.ReadAsync<StudentDetailDto>();
        Assert.Equal("+905449998877", updated.Contact.Phone);
        Assert.Equal(["Anne Yeni", "Baba Yeni"], updated.Contact.Guardians.Select(g => g.FullName));

        // Kimlik bilgileri: onaydan sonra kilitli (TC'yi değiştirme denemesi reddedilir)
        using var identityUpdate = await client.PutJsonAsync(
            "/api/v1/me/student/registration",
            new UpdateMyRegistrationRequest(Requests.Personal(), Requests.School(mine.School.Department.Id), updated.Version));
        Assert.Equal(HttpStatusCode.Forbidden, identityUpdate.StatusCode);
        Assert.Equal("student.registration_locked", await identityUpdate.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task UpdatingWithStaleVersion_Returns409()
    {
        var (studentUser, _) = await factory.Data.CreateStudentAsync();
        using var client = await factory.CreateClientForAsync(studentUser);
        var mine = await GetMineAsync(client);

        using var first = await client.PutJsonAsync("/api/v1/me/student/contact", new UpdateMyContactRequest(Requests.Contact(), mine.Version));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        // Aynı (artık eski) sürümle ikinci güncelleme: başkasının değişikliğini ezmemek için reddedilir
        using var second = await client.PutJsonAsync("/api/v1/me/student/contact", new UpdateMyContactRequest(Requests.Contact(), mine.Version));
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("concurrency.conflict", await second.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task Official_CreatesStudent_InvitationIsQueued_DuplicateNationalIdIsRejected()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));
        var email = $"yeni-{Guid.NewGuid():N}@test.local";
        var request = new CreateStudentRequest(email, Requests.Personal(), Requests.School(department.Id), Requests.Contact());

        using var created = await client.PostJsonAsync("/api/v1/students", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.Location);
        var student = await created.ReadAsync<StudentDetailDto>();
        Assert.Equal(RegistrationStatus.Approved, student.Registration.Status);
        Assert.NotNull(await factory.Data.LatestEmailAsync(email, "Hesabınız oluşturuldu"));

        var duplicate = request with { Email = $"baska-{Guid.NewGuid():N}@test.local", School = Requests.School(department.Id) };
        using var conflict = await client.PostJsonAsync("/api/v1/students", duplicate);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal("student.duplicate_national_id", await conflict.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task Official_UpdatesAllFields_FullNameOfAccountFollows()
    {
        var (studentUser, student) = await factory.Data.CreateStudentAsync();
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));
        var current = await TestData.GetStudentAsync(student.Id, client);

        var request = new UpdateStudentRequest(
            Requests.Personal(current.Personal.NationalId, "Düzeltilmiş", "Soyad"),
            Requests.School(current.School.Department.Id, current.School.StudentNumber) with { ClassYear = 3 },
            Requests.Contact(),
            current.Version);
        using var response = await client.PutJsonAsync($"/api/v1/students/{student.Id}", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.ReadAsync<StudentDetailDto>();
        Assert.Equal("Düzeltilmiş", updated.Personal.FirstName);
        Assert.Equal(3, updated.School.ClassYear);
        var fullName = await factory.WithDbContextAsync(db => db.Users.Where(u => u.Id == studentUser.Id).Select(u => u.FullName).SingleAsync());
        Assert.Equal("Düzeltilmiş Soyad", fullName);
    }

    [Fact]
    public async Task Graduation_EndsAdvisorAssignment()
    {
        var (advisorUser, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        using var officialClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));
        using var advisorClient = await factory.CreateClientForAsync(advisorUser);
        var current = await TestData.GetStudentAsync(student.Id, officialClient);

        using var response = await officialClient.PutJsonAsync(
            $"/api/v1/students/{student.Id}/academic-status", new ChangeAcademicStatusRequest(AcademicStatus.Graduated, current.Version));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var graduated = await response.ReadAsync<StudentDetailDto>();
        Assert.Equal(AcademicStatus.Graduated, graduated.AcademicStatus);
        Assert.Null(graduated.CurrentAdvisor);

        // Danışman artık mezun öğrencinin bilgilerini göremez
        using var advisorAccess = await advisorClient.GetAsync(new Uri($"/api/v1/students/{student.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Forbidden, advisorAccess.StatusCode);
    }

    [Fact]
    public async Task Student_SeesOwnAdvisorContactInfo()
    {
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        var (studentUser, _) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        using var client = await factory.CreateClientForAsync(studentUser);

        using var response = await client.GetAsync(new Uri("/api/v1/me/student/advisor", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var contact = await response.ReadAsync<AdvisorContactDto>();
        Assert.Equal(advisor.Email, contact.Email);
        Assert.Equal("Pazartesi 10:00-12:00", contact.OfficeHours);
        Assert.StartsWith("Dr. Öğr. Üyesi", contact.FullName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Student_WithoutAdvisor_Gets404ForAdvisorInfo()
    {
        var (studentUser, _) = await factory.Data.CreateStudentAsync();
        using var client = await factory.CreateClientForAsync(studentUser);

        using var response = await client.GetAsync(new Uri("/api/v1/me/student/advisor", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("student.no_advisor", await response.ReadErrorCodeAsync());
    }

    private static async Task<StudentDetailDto> GetMineAsync(HttpClient studentClient)
    {
        using var response = await studentClient.GetAsync(new Uri("/api/v1/me/student", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<StudentDetailDto>();
    }
}
