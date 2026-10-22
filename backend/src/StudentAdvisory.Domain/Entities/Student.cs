using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Domain.Entities;

/// <summary>
/// Öğrenci kaydı. Öğrenci sisteme kendisi kayıt olur (<see cref="Register"/>) ve kayıt Öğrenci İşleri
/// tarafından onaylanır. Onaydan sonra kimlik ve okul bilgileri öğrenci için kilitlenir; iletişim, adres
/// ve veli bilgilerini öğrenci her zaman güncelleyebilir.
/// </summary>
public sealed class Student : TrashableEntity, IHasTimestamps
{
    public const int MaxGuardians = 4;
    public const int MaxClassYear = 7;

    private readonly List<StudentGuardian> _guardians = [];

    private Student()
    {
    }

    private Student(
        Guid userId,
        string email,
        PersonalDetails personal,
        SchoolDetails school,
        ContactDetails contact,
        IEnumerable<GuardianDetails> guardians)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        UserId = userId;
        Email = email.Trim();
        UpdatePersonalInfo(personal);
        UpdateSchoolInfo(school);
        UpdateContactInfo(contact);
        ReplaceGuardians(guardians);
    }

    /// <summary>Öğrencinin giriş hesabı.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Öğrencinin e-posta adresi (giriş e-postasıyla aynıdır).</summary>
    public string Email { get; private set; } = null!;

    // --- Kimlik bilgileri ---
    public string FirstName { get; private set; } = null!;
    public string LastName { get; private set; } = null!;

    /// <summary>TC kimlik no. Veritabanında şifreli saklanır.</summary>
    public string NationalId { get; private set; } = null!;

    /// <summary>
    /// TC kimlik no'nun anahtarlı özeti (blind index). Şifreli alanda arama yapmadan tekrar kaydı engellemek
    /// ve TC ile arama yapabilmek için kullanılır. Veritabanı katmanı tarafından otomatik doldurulur.
    /// </summary>
    public string NationalIdHash { get; private set; } = null!;

    public DateOnly BirthDate { get; private set; }
    public string? BirthPlace { get; private set; }
    public Gender Gender { get; private set; }

    /// <summary>Uyruk, ISO 3166 iki harfli ülke kodu (ör. "TR").</summary>
    public string Nationality { get; private set; } = null!;

    // --- İletişim ve adres ---

    /// <summary>
    /// Cep telefonu, uluslararası biçimde (+905xxxxxxxxx). Okul sisteminden aktarılan kayıtlarda boş olabilir;
    /// öğrenci ilk girişinde tamamlar (formlarda zorunludur).
    /// </summary>
    public string? Phone { get; private set; }

    public string? City { get; private set; }
    public string? District { get; private set; }
    public string? AddressLine { get; private set; }
    public string? PostalCode { get; private set; }

    public IReadOnlyCollection<StudentGuardian> Guardians => _guardians.AsReadOnly();

    // --- Okul bilgileri ---
    public string StudentNumber { get; private set; } = null!;
    public Guid DepartmentId { get; private set; }
    public Department? Department { get; private set; }

    /// <summary>Sınıf (0 = hazırlık).</summary>
    public int ClassYear { get; private set; }

    public DateOnly EnrollmentDate { get; private set; }
    public AcademicStatus AcademicStatus { get; private set; } = AcademicStatus.Active;

    // --- Kayıt onay süreci ---
    public RegistrationStatus RegistrationStatus { get; private set; }
    public DateTimeOffset SubmittedAt { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }
    public Guid? ReviewedByUserId { get; private set; }
    public string? RejectionReason { get; private set; }

    // --- KVKK ---

    /// <summary>Öğrencinin onayladığı aydınlatma metni sürümü. Öğrenci İşleri'nin açtığı kayıtlarda boştur.</summary>
    public string? KvkkConsentVersion { get; private set; }

    public DateTimeOffset? KvkkConsentedAt { get; private set; }

    /// <summary>Kayıt en son okulun öğrenci bilgi sisteminden ne zaman güncellendi (hiç aktarılmadıysa boş).</summary>
    public DateTimeOffset? LastSyncedFromRegistryAt { get; private set; }

    /// <summary>Ad, soyad, numara ve e-postanın aramaya uygun sadeleştirilmiş hâli.</summary>
    public string SearchText { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Eşzamanlı güncellemeleri yakalamak için sürüm (PostgreSQL xmin).</summary>
    public uint Version { get; private set; }

    public string FullName => $"{FirstName} {LastName}";

    public bool IsApproved => RegistrationStatus == RegistrationStatus.Approved;

    /// <summary>Telefon ve en az bir veli/yakın bilgisi girilmiş mi? (Okul sisteminden gelen kayıtlarda eksik olabilir.)</summary>
    public bool IsContactInfoComplete => Phone is not null && _guardians.Count > 0;

    /// <summary>Öğrencinin sisteme kendisinin yaptığı kayıt: onay bekler.</summary>
    public static Student Register(
        Guid userId,
        string email,
        PersonalDetails personal,
        SchoolDetails school,
        ContactDetails contact,
        IEnumerable<GuardianDetails> guardians,
        string kvkkConsentVersion,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kvkkConsentVersion);

        return new Student(userId, email, personal, school, contact, guardians)
        {
            RegistrationStatus = RegistrationStatus.PendingApproval,
            SubmittedAt = now,
            KvkkConsentVersion = kvkkConsentVersion,
            KvkkConsentedAt = now,
        };
    }

    /// <summary>Öğrenci İşleri'nin doğrudan açtığı kayıt: onaylı başlar.</summary>
    public static Student CreateApproved(
        Guid userId,
        string email,
        PersonalDetails personal,
        SchoolDetails school,
        ContactDetails contact,
        IEnumerable<GuardianDetails> guardians,
        Guid createdByUserId,
        DateTimeOffset now) =>
        new(userId, email, personal, school, contact, guardians)
        {
            RegistrationStatus = RegistrationStatus.Approved,
            SubmittedAt = now,
            ReviewedAt = now,
            ReviewedByUserId = createdByUserId,
        };

    public void UpdatePersonalInfo(PersonalDetails personal)
    {
        ArgumentNullException.ThrowIfNull(personal);
        ArgumentException.ThrowIfNullOrWhiteSpace(personal.FirstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(personal.LastName);
        ArgumentException.ThrowIfNullOrWhiteSpace(personal.Nationality);
        if (!TurkishNationalId.IsValid(personal.NationalId))
        {
            throw new DomainRuleException("student.invalid_national_id", "TC kimlik numarası geçersiz.");
        }

        FirstName = personal.FirstName.Trim();
        LastName = personal.LastName.Trim();
        NationalId = personal.NationalId;
        BirthDate = personal.BirthDate;
        BirthPlace = NullIfEmpty(personal.BirthPlace);
        Gender = personal.Gender;
        Nationality = personal.Nationality.Trim().ToUpperInvariant();
        RefreshSearchText();
    }

    public void UpdateSchoolInfo(SchoolDetails school)
    {
        ArgumentNullException.ThrowIfNull(school);
        ArgumentException.ThrowIfNullOrWhiteSpace(school.StudentNumber);
        if (school.ClassYear is < 0 or > MaxClassYear)
        {
            throw new DomainRuleException("student.invalid_class_year", $"Sınıf 0 ile {MaxClassYear} arasında olmalı.");
        }

        StudentNumber = school.StudentNumber.Trim();
        DepartmentId = school.DepartmentId;
        ClassYear = school.ClassYear;
        EnrollmentDate = school.EnrollmentDate;
        RefreshSearchText();
    }

    public void UpdateContactInfo(ContactDetails contact)
    {
        ArgumentNullException.ThrowIfNull(contact);

        Phone = NullIfEmpty(contact.Phone);
        City = NullIfEmpty(contact.City);
        District = NullIfEmpty(contact.District);
        AddressLine = NullIfEmpty(contact.AddressLine);
        PostalCode = NullIfEmpty(contact.PostalCode);
    }

    public void ReplaceGuardians(IEnumerable<GuardianDetails> guardians)
    {
        ArgumentNullException.ThrowIfNull(guardians);
        var list = guardians.ToList();
        if (list.Count > MaxGuardians)
        {
            throw new DomainRuleException("student.invalid_guardian_count", $"En fazla {MaxGuardians} veli / yakın bilgisi girilebilir.");
        }

        _guardians.Clear();
        _guardians.AddRange(list.Select((g, index) => new StudentGuardian(Id, index, g)));
    }

    public void Approve(Guid reviewerUserId, DateTimeOffset now)
    {
        EnsurePending();
        RegistrationStatus = RegistrationStatus.Approved;
        ReviewedAt = now;
        ReviewedByUserId = reviewerUserId;
        RejectionReason = null;
    }

    public void Reject(Guid reviewerUserId, string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        EnsurePending();
        RegistrationStatus = RegistrationStatus.Rejected;
        ReviewedAt = now;
        ReviewedByUserId = reviewerUserId;
        RejectionReason = reason.Trim();
    }

    /// <summary>Reddedilen kaydı öğrenci bilgilerini düzelttikten sonra tekrar onaya gönderir.</summary>
    public void Resubmit(DateTimeOffset now)
    {
        if (RegistrationStatus != RegistrationStatus.Rejected)
        {
            throw new DomainRuleException("student.not_rejected", "Yalnızca reddedilmiş kayıtlar tekrar gönderilebilir.");
        }

        RegistrationStatus = RegistrationStatus.PendingApproval;
        SubmittedAt = now;
    }

    public void ChangeAcademicStatus(AcademicStatus status)
    {
        if (!IsApproved)
        {
            throw new DomainRuleException("student.not_approved", "Onaylanmamış kaydın akademik durumu değiştirilemez.");
        }

        AcademicStatus = status;
    }

    /// <summary>Kaydın okul sisteminden güncellendiğini işaretler.</summary>
    public void MarkSyncedFromRegistry(DateTimeOffset now) => LastSyncedFromRegistryAt = now;

    private void EnsurePending()
    {
        if (RegistrationStatus != RegistrationStatus.PendingApproval)
        {
            throw new DomainRuleException("student.not_pending", "Bu kayıt onay beklemiyor.");
        }
    }

    private void RefreshSearchText() => SearchText = Common.SearchText.Fold(FirstName, LastName, StudentNumber, Email);

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
