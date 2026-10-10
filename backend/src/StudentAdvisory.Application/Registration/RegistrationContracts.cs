using FluentValidation;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Students;

namespace StudentAdvisory.Application.Registration;

/// <summary>Öğrencinin sisteme kendisinin kayıt olması.</summary>
public sealed record RegisterStudentRequest(
    string Email,
    string Password,
    PersonalInfoInput Personal,
    SchoolInfoInput School,
    ContactInfoInput Contact,
    bool KvkkConsent,
    string KvkkConsentVersion);

public sealed record RegistrationResponse(Guid StudentId, string Message);

public sealed record PrivacyNoticeDto(string Version, string Title, string Content);

public sealed class RegistrationOptions
{
    public const string SectionName = "Registration";

    /// <summary>Kapalıysa öğrenciler kendileri kayıt olamaz; kayıtları yalnızca Öğrenci İşleri açar.</summary>
    public bool SelfRegistrationEnabled { get; set; } = true;

    /// <summary>
    /// Boş değilse yalnızca bu alan adlarındaki e-postalarla kayıt olunabilir (ör. "ogr.okul.edu.tr").
    /// Okul e-postası zorunlu tutularak dışarıdan sahte kayıtların önüne geçilir.
    /// </summary>
    public IList<string> AllowedEmailDomains { get; } = [];

    /// <summary>Güncel KVKK aydınlatma metni sürümü. Metin değişince artırılır; öğrenci güncel sürümü onaylamalıdır.</summary>
    public string KvkkConsentVersion { get; set; } = "2026-10";

    /// <summary>
    /// E-postası bu kadar gün içinde doğrulanmayan (ve onaylanmamış) öğrenci kayıtları silinir. Böylece başkasının
    /// TC'si / öğrenci numarasıyla açılıp hiç doğrulanmayan bir kayıt, gerçek öğrencinin kaydını sonsuza kadar engelleyemez.
    /// </summary>
    public int UnconfirmedRetentionDays { get; set; } = 7;

    /// <summary>Doğrulanmamış kayıt temizliği arka planda çalışsın mı (testlerde elle çalıştırılır).</summary>
    public bool CleanupWorkerEnabled { get; set; } = true;

    public int CleanupIntervalMinutes { get; set; } = 60;

    /// <summary>Tanımlı alan adları (ortam değişkeninden boş gelen değerler yok sayılır).</summary>
    public IReadOnlyList<string> EffectiveEmailDomains =>
        [.. AllowedEmailDomains.Where(d => !string.IsNullOrWhiteSpace(d)).Select(d => d.Trim())];

    public bool IsEmailDomainAllowed(string email)
    {
        ArgumentNullException.ThrowIfNull(email);
        var domains = EffectiveEmailDomains;
        if (domains.Count == 0)
        {
            return true;
        }

        var at = email.LastIndexOf('@');
        var domain = at >= 0 ? email[(at + 1)..].Trim() : string.Empty;
        return domains.Any(d => string.Equals(d, domain, StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class RegisterStudentRequestValidator : AbstractValidator<RegisterStudentRequest>
{
    public RegisterStudentRequestValidator(
        IValidator<PersonalInfoInput> personal, IValidator<SchoolInfoInput> school, IValidator<ContactInfoInput> contact)
    {
        RuleFor(x => x.Email).Email().WithName("E-posta");
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128).WithName("Şifre");
        RuleFor(x => x.Personal).NotNull().SetValidator(personal).WithName("Kimlik bilgileri");
        RuleFor(x => x.School).NotNull().SetValidator(school).WithName("Okul bilgileri");
        RuleFor(x => x.Contact).NotNull().SetValidator(contact).WithName("İletişim bilgileri");
        RuleFor(x => x.KvkkConsent)
            .Equal(true)
            .WithMessage("Kayıt için KVKK aydınlatma metnini okuyup onaylamanız gerekiyor.")
            .WithName("KVKK onayı");
        RuleFor(x => x.KvkkConsentVersion).NotEmpty().MaximumLength(20).WithName("Aydınlatma metni sürümü");
    }
}

public static class RegistrationErrors
{
    public static readonly Error Disabled = Error.Forbidden(
        "registration.disabled",
        "Öğrenci kaydı şu anda kapalı. Lütfen Öğrenci İşleri ile iletişime geçin.");

    public static readonly Error OutdatedConsent = Error.Validation(
        "registration.outdated_consent",
        "kvkkConsentVersion",
        "Aydınlatma metni güncellendi. Lütfen güncel metni okuyup tekrar onaylayın.");

    public static Error EmailDomainNotAllowed(IEnumerable<string> domains) => Error.Validation(
        "registration.email_domain_not_allowed",
        "email",
        $"Kayıt için okul e-posta adresinizi kullanın ({string.Join(", ", domains.Select(d => "@" + d))}).");
}
