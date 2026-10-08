using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Organization;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Students;

// ------------------------------------------------------------------
// Form bölümleri (girdi). Kayıt, öğrencinin kendi güncellemesi ve
// Öğrenci İşleri formları aynı bölümleri kullanır; çıktılar da aynı şekildedir.
// ------------------------------------------------------------------

public sealed record PersonalInfoInput(
    string FirstName,
    string LastName,
    string NationalId,
    DateOnly BirthDate,
    string? BirthPlace,
    Gender Gender,
    string Nationality);

public sealed record SchoolInfoInput(string StudentNumber, Guid DepartmentId, int ClassYear, DateOnly EnrollmentDate);

public sealed record AddressInput(string? City, string? District, string? AddressLine, string? PostalCode);

public sealed record GuardianInput(GuardianRelationship Relationship, string FullName, string Phone, string? Email, bool IsEmergencyContact);

public sealed record ContactInfoInput(string Phone, AddressInput Address, IReadOnlyList<GuardianInput> Guardians);

// ------------------------------------------------------------------
// İstekler
// ------------------------------------------------------------------

/// <summary>Öğrenci İşleri'nin öğrenci kaydı açması. Öğrenciye şifre belirleme bağlantısı gönderilir.</summary>
public sealed record CreateStudentRequest(string Email, PersonalInfoInput Personal, SchoolInfoInput School, ContactInfoInput Contact);

/// <summary>Öğrenci İşleri'nin tüm bilgileri güncellemesi.</summary>
public sealed record UpdateStudentRequest(PersonalInfoInput Personal, SchoolInfoInput School, ContactInfoInput Contact, uint Version);

public sealed record ApproveStudentRequest(Guid? AdvisorId, uint Version);

public sealed record RejectStudentRequest(string Reason, uint Version);

public sealed record ChangeAcademicStatusRequest(AcademicStatus Status, uint Version);

public sealed record AssignAdvisorRequest(Guid AdvisorId, string? Reason);

/// <summary>Öğrencinin iletişim, adres ve veli bilgilerini güncellemesi (her zaman serbest).</summary>
public sealed record UpdateMyContactRequest(ContactInfoInput Contact, uint Version);

/// <summary>Öğrencinin kimlik ve okul bilgilerini güncellemesi (yalnızca kayıt onaylanmadan önce).</summary>
public sealed record UpdateMyRegistrationRequest(PersonalInfoInput Personal, SchoolInfoInput School, uint Version);

public sealed record ResubmitRegistrationRequest(uint Version);

public sealed record StudentListQuery : IPagedQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;

    /// <summary>Ad, soyad, öğrenci no veya e-postada arar. Öğrenci İşleri 11 haneli TC ile de arayabilir.</summary>
    public string? Search { get; init; }

    public Guid? FacultyId { get; init; }
    public Guid? DepartmentId { get; init; }
    public int? ClassYear { get; init; }
    public AcademicStatus? AcademicStatus { get; init; }
    public RegistrationStatus? RegistrationStatus { get; init; }
    public Guid? AdvisorId { get; init; }

    /// <summary>true: danışmanı olanlar, false: danışmanı olmayanlar.</summary>
    public bool? HasAdvisor { get; init; }

    /// <summary>name, -name, studentNumber, -studentNumber, submittedAt, -submittedAt, classYear, -classYear</summary>
    public string? Sort { get; init; }
}

// ------------------------------------------------------------------
// Yanıtlar
// ------------------------------------------------------------------

public sealed record AdvisorRef(Guid Id, string FullName, string Email);

public sealed record PersonalInfoDto(
    string FirstName,
    string LastName,
    string NationalId,
    bool NationalIdMasked,
    DateOnly BirthDate,
    string? BirthPlace,
    Gender Gender,
    string Nationality);

public sealed record SchoolInfoDto(string StudentNumber, DepartmentRef Department, int ClassYear, DateOnly EnrollmentDate);

public sealed record AddressDto(string? City, string? District, string? AddressLine, string? PostalCode);

public sealed record GuardianDto(Guid Id, GuardianRelationship Relationship, string FullName, string Phone, string? Email, bool IsEmergencyContact);

public sealed record ContactInfoDto(string Phone, AddressDto Address, IReadOnlyList<GuardianDto> Guardians);

public sealed record RegistrationInfoDto(
    RegistrationStatus Status,
    DateTimeOffset SubmittedAt,
    DateTimeOffset? ReviewedAt,
    string? RejectionReason,
    string? KvkkConsentVersion,
    DateTimeOffset? KvkkConsentedAt);

public sealed record StudentDetailDto(
    Guid Id,
    string Email,
    PersonalInfoDto Personal,
    SchoolInfoDto School,
    ContactInfoDto Contact,
    AcademicStatus AcademicStatus,
    RegistrationInfoDto Registration,
    AdvisorRef? CurrentAdvisor,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    uint Version);

public sealed record StudentListItemDto(
    Guid Id,
    string StudentNumber,
    string FirstName,
    string LastName,
    string Email,
    string DepartmentName,
    string DepartmentCode,
    int ClassYear,
    AcademicStatus AcademicStatus,
    RegistrationStatus RegistrationStatus,
    DateTimeOffset SubmittedAt,
    AdvisorRef? CurrentAdvisor);

public sealed record AssignmentHistoryItemDto(
    Guid Id,
    AdvisorRef Advisor,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    string? Reason,
    Guid AssignedByUserId,
    string AssignedByName);

/// <summary>Öğrencinin gördüğü danışman iletişim bilgileri.</summary>
public sealed record AdvisorContactDto(
    string FullName,
    AcademicTitle Title,
    string Email,
    string? OfficePhone,
    string? OfficeLocation,
    string? OfficeHours,
    DepartmentRef Department);
