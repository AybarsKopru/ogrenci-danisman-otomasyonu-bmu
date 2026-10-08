using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.SchoolRegistry;

/// <summary>
/// Okulun öğrenci bilgi sisteminden gelen öğrenci kaydı (sistemimizin ortak biçimi).
/// Okulun API'sindeki alan adları/kodları bu biçime bağlantı sınıfı (ISchoolRegistryClient uygulaması) içinde çevrilir.
/// </summary>
public sealed record RegistryStudent(
    string StudentNumber,
    string NationalId,
    string FirstName,
    string LastName,
    DateOnly BirthDate,
    string? BirthPlace,
    Gender Gender,
    string Nationality,
    string? Email,
    string? Phone,
    string DepartmentCode,
    int ClassYear,
    DateOnly EnrollmentDate,
    AcademicStatus AcademicStatus,
    IReadOnlyList<RegistryGuardian> Guardians);

public sealed record RegistryGuardian(GuardianRelationship Relationship, string FullName, string Phone, string? Email);

/// <summary>
/// Okulun öğrenci bilgi sistemiyle bağlantı. Şu an deneme verisi üreten bir uygulaması var; okulun API anahtarı ve
/// belgeleri gelince bu arayüzün HTTP uygulaması yazılır, sistemin geri kalanı değişmez.
/// </summary>
public interface ISchoolRegistryClient
{
    /// <summary>Kullanıcıya gösterilecek kaynak adı (ör. "Okul Öğrenci Bilgi Sistemi").</summary>
    string DisplayName { get; }

    /// <summary>Tüm öğrencileri sayfa sayfa okur (binlerce kayıt belleğe tek seferde alınmaz).</summary>
    IAsyncEnumerable<RegistryStudent> GetStudentsAsync(CancellationToken cancellationToken);

    Task<RegistryStudent?> FindByStudentNumberAsync(string studentNumber, CancellationToken cancellationToken);
}

/// <summary>Okul sistemine ulaşılamadığında veya beklenmeyen yanıt geldiğinde; mesaj kullanıcıya gösterilir.</summary>
public sealed class SchoolRegistryException : Exception
{
    public SchoolRegistryException()
        : this("Okul öğrenci bilgi sistemine ulaşılamadı.")
    {
    }

    public SchoolRegistryException(string message)
        : base(message)
    {
    }

    public SchoolRegistryException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
