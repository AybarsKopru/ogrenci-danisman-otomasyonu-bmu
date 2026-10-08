using System.Net;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Application.Registration;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Registration;

[Collection(ApiTestGroup.Name)]
public class RegistrationTests(ApiFactory factory)
{
    private const string RegisterUrl = "/api/v1/registrations";

    [Fact]
    public async Task FullFlow_Register_ConfirmEmail_Login_SeesPendingRegistration()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var request = Requests.Registration(department.Id);
        using var client = factory.CreateApiClient();

        // 1) Kayıt
        using var registered = await client.PostJsonAsync(RegisterUrl, request);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var registration = await registered.ReadAsync<RegistrationResponse>();
        Assert.NotEqual(Guid.Empty, registration.StudentId);

        // 2) E-posta doğrulanmadan giriş yapılamaz
        using var beforeConfirm = await AuthApi.LoginAsync(client, request.Email, request.Password);
        Assert.Equal(HttpStatusCode.Forbidden, beforeConfirm.StatusCode);

        // 3) Doğrulama e-postası kuyruğa alındı; bağlantıyla e-posta doğrulanır
        var email = await factory.Data.LatestEmailAsync(request.Email, "doğrulayın");
        var (userId, token) = TestData.ParseLink(email);
        Assert.StartsWith($"{ApiFactory.PublicBaseUrl}/eposta-dogrula?", email.TextBody[email.TextBody.IndexOf(ApiFactory.PublicBaseUrl, StringComparison.Ordinal)..], StringComparison.Ordinal);
        using var confirmed = await client.PostJsonAsync("/api/v1/auth/confirm-email", new ConfirmEmailRequest(userId, token));
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);

        // 4) Giriş yapar ve kaydını "onay bekliyor" olarak görür; telefon tek biçime getirilmiş
        var login = await AuthApi.LoginSuccessfullyAsync(client, new TestUser(userId, request.Email, request.Password));
        using var me = await AuthApi.SendWithTokenAsync(client, HttpMethod.Get, "/api/v1/me/student", login.Body.AccessToken);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var student = await me.ReadAsync<StudentDetailDto>();
        Assert.Equal(RegistrationStatus.PendingApproval, student.Registration.Status);
        Assert.Equal(ApiFactory.KvkkVersion, student.Registration.KvkkConsentVersion);
        Assert.Equal("+905321234567", student.Contact.Phone);
        Assert.Equal(request.Personal.NationalId, student.Personal.NationalId);
        Assert.False(student.Personal.NationalIdMasked);
        Assert.Null(student.CurrentAdvisor);
        Assert.Single(student.Contact.Guardians);
    }

    [Fact]
    public async Task Register_WithInvalidNationalIdAndPhone_ReturnsFieldErrors()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var request = Requests.Registration(
            department.Id,
            personal: Requests.Personal(nationalId: "12345678901"),
            contact: Requests.Contact(phone: "123"));
        using var client = factory.CreateApiClient();

        using var response = await client.PostJsonAsync(RegisterUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadValidationErrorsAsync();
        Assert.Contains("TC kimlik no", Assert.Single(errors["personal.nationalId"]), StringComparison.Ordinal);
        Assert.Contains("telefon", Assert.Single(errors["contact.phone"]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Register_WithoutGuardians_ReturnsFieldError()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var contact = Requests.Contact() with { Guardians = [] };
        using var client = factory.CreateApiClient();

        using var response = await client.PostJsonAsync(RegisterUrl, Requests.Registration(department.Id, contact: contact));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadValidationErrorsAsync()).ContainsKey("contact.guardians"));
    }

    [Fact]
    public async Task Register_WithoutKvkkConsent_IsRejected()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        using var client = factory.CreateApiClient();

        using var response = await client.PostJsonAsync(RegisterUrl, Requests.Registration(department.Id, kvkkConsent: false));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadValidationErrorsAsync()).ContainsKey("kvkkConsent"));
    }

    [Fact]
    public async Task Register_WithOutdatedKvkkVersion_IsRejected()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        using var client = factory.CreateApiClient();

        using var response = await client.PostJsonAsync(RegisterUrl, Requests.Registration(department.Id, kvkkVersion: "2020-01"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("registration.outdated_consent", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task Register_ToInactiveDepartment_IsRejected()
    {
        var department = await factory.Data.CreateDepartmentAsync(active: false);
        using var client = factory.CreateApiClient();

        using var response = await client.PostJsonAsync(RegisterUrl, Requests.Registration(department.Id));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("department.unavailable", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task Register_WithWeakPassword_ReturnsTurkishPasswordRules()
    {
        var department = await factory.Data.CreateDepartmentAsync();
        var request = Requests.Registration(department.Id) with { Password = "kisa" };
        using var client = factory.CreateApiClient();

        using var response = await client.PostJsonAsync(RegisterUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Şifre en az 10 karakter olmalı.", (await response.ReadValidationErrorsAsync())["password"]);
    }

    [Fact]
    public async Task Register_WithAlreadyRegisteredNationalId_ReturnsGenericConflict()
    {
        var existing = await factory.Data.CreateStudentAsync();
        var department = await factory.Data.CreateDepartmentAsync();
        using var client = factory.CreateApiClient();

        using var response = await client.PostJsonAsync(
            RegisterUrl,
            Requests.Registration(department.Id, personal: Requests.Personal(nationalId: existing.Student.NationalId)));

        // Hangi alanın çakıştığı söylenmez (başkasının TC'sinin kayıtlı olup olmadığı öğrenilemesin)
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("registration.duplicate", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task Register_WithAlreadyUsedEmail_ReturnsGenericConflict()
    {
        var existingUser = await factory.CreateUserAsync(StudentAdvisory.Domain.Common.Roles.Advisor);
        var department = await factory.Data.CreateDepartmentAsync();
        using var client = factory.CreateApiClient();

        using var response = await client.PostJsonAsync(RegisterUrl, Requests.Registration(department.Id, email: existingUser.Email));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("registration.duplicate", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task ConfirmEmail_WithTamperedToken_IsRejected()
    {
        var user = await factory.CreateUserAsync(StudentAdvisory.Domain.Common.Roles.Student, emailConfirmed: false);
        using var client = factory.CreateApiClient();

        using var response = await client.PostJsonAsync("/api/v1/auth/confirm-email", new ConfirmEmailRequest(user.Id, "bozuk-token"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("auth.invalid_link", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task PrivacyNotice_IsPublicAndHasCurrentVersion()
    {
        using var client = factory.CreateApiClient();

        using var response = await client.GetAsync(new Uri("/api/v1/legal/kvkk", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var notice = await response.ReadAsync<PrivacyNoticeDto>();
        Assert.Equal(ApiFactory.KvkkVersion, notice.Version);
        Assert.Contains("6698 sayılı", notice.Content, StringComparison.Ordinal);
    }
}
