using Microsoft.Extensions.Options;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Organization;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Registration;

/// <summary>
/// Öğrencinin kendi kaydı. Akış: form → e-posta doğrulama bağlantısı → Öğrenci İşleri onayı → danışman ataması.
/// </summary>
public sealed class RegistrationService(
    IAppDbContext db,
    IIdentityService identity,
    IAccountNotifier notifier,
    INationalIdIndex nationalIdIndex,
    IOptions<RegistrationOptions> options,
    IAuditContext auditContext,
    TimeProvider timeProvider)
{
    public async Task<Result<RegistrationResponse>> RegisterAsync(RegisterStudentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var settings = options.Value;

        if (!settings.SelfRegistrationEnabled)
        {
            return RegistrationErrors.Disabled;
        }

        if (!string.Equals(request.KvkkConsentVersion, settings.KvkkConsentVersion, StringComparison.Ordinal))
        {
            return RegistrationErrors.OutdatedConsent;
        }

        var email = request.Email.Trim();
        if (!settings.IsEmailDomainAllowed(email))
        {
            return RegistrationErrors.EmailDomainNotAllowed(settings.EffectiveEmailDomains);
        }

        var personal = request.Personal.ToDomain();
        var school = request.School.ToDomain();
        if (!await db.IsDepartmentOpenAsync(school.DepartmentId, cancellationToken))
        {
            return OrganizationErrors.DepartmentUnavailable("school.departmentId");
        }

        // Hangi bilginin (e-posta, TC, öğrenci no) çakıştığı söylenmez: başkasının kayıtlı olup olmadığı öğrenilemesin
        if (await identity.EmailExistsAsync(email, cancellationToken)
            || await db.FindDuplicateAsync(nationalIdIndex, personal.NationalId, school.StudentNumber, null, cancellationToken) is not null)
        {
            return StudentErrors.DuplicateRegistration;
        }

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        var account = await identity.CreateUserAsync(
            new NewUserAccount(email, $"{personal.FirstName} {personal.LastName}", Roles.Student, request.Password, EmailConfirmed: false),
            cancellationToken);
        if (!account.IsSuccess)
        {
            return account.Error!;
        }

        auditContext.ActAs(account.Value);
        var student = Student.Register(
            account.Value,
            email,
            personal,
            school,
            request.Contact.ToDomain(),
            request.Contact.ToGuardians(),
            settings.KvkkConsentVersion,
            timeProvider.GetUtcNow());
        db.Students.Add(student);

        await notifier.QueueEmailConfirmationAsync(account.Value, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new RegistrationResponse(
            student.Id,
            "Kaydınız alındı. E-posta adresinize gönderilen bağlantıyla adresinizi doğrulayın. "
            + "Kaydınız Öğrenci İşleri tarafından onaylandıktan sonra danışmanınız atanacaktır.");
    }
}
