using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Domain.Entities;

/// <summary>
/// Öğrencinin kayıt bilgileri. Güncelleme metotları yetki sınırlarına göre gruplanmıştır:
/// öğrenci yalnızca <see cref="UpdateContactInfo"/> ile kendi iletişim bilgilerini değiştirebilir.
/// </summary>
public sealed class Student : Entity, IHasTimestamps
{
    private Student()
    {
    }

    public Student(
        Guid userId,
        string studentNumber,
        string firstName,
        string lastName,
        Guid departmentId,
        int classYear,
        DateOnly enrollmentDate)
    {
        UserId = userId;
        UpdateSchoolInfo(studentNumber, departmentId, classYear, enrollmentDate);
        UpdatePersonalInfo(firstName, lastName, nationalId: null, birthDate: null);
    }

    /// <summary>Öğrencinin giriş hesabı.</summary>
    public Guid UserId { get; private set; }

    public string StudentNumber { get; private set; } = null!;
    public string FirstName { get; private set; } = null!;
    public string LastName { get; private set; } = null!;

    /// <summary>TC kimlik no. Veritabanında şifreli saklanır.</summary>
    public string? NationalId { get; private set; }

    public DateOnly? BirthDate { get; private set; }

    public string? Phone { get; private set; }
    public string? Address { get; private set; }
    public string? ContactEmail { get; private set; }

    public string? GuardianName { get; private set; }
    public string? GuardianPhone { get; private set; }

    public Guid DepartmentId { get; private set; }
    public Department? Department { get; private set; }

    /// <summary>Sınıf (0 = hazırlık).</summary>
    public int ClassYear { get; private set; }

    public DateOnly EnrollmentDate { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public string FullName => $"{FirstName} {LastName}";

    /// <summary>Öğrencinin kendisinin de güncelleyebildiği alanlar.</summary>
    public void UpdateContactInfo(string? phone, string? address, string? contactEmail)
    {
        Phone = NullIfEmpty(phone);
        Address = NullIfEmpty(address);
        ContactEmail = NullIfEmpty(contactEmail);
    }

    public void UpdatePersonalInfo(string firstName, string lastName, string? nationalId, DateOnly? birthDate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(lastName);
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        NationalId = NullIfEmpty(nationalId);
        BirthDate = birthDate;
    }

    public void UpdateGuardianInfo(string? guardianName, string? guardianPhone)
    {
        GuardianName = NullIfEmpty(guardianName);
        GuardianPhone = NullIfEmpty(guardianPhone);
    }

    public void UpdateSchoolInfo(string studentNumber, Guid departmentId, int classYear, DateOnly enrollmentDate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(studentNumber);
        ArgumentOutOfRangeException.ThrowIfNegative(classYear);
        StudentNumber = studentNumber.Trim();
        DepartmentId = departmentId;
        ClassYear = classYear;
        EnrollmentDate = enrollmentDate;
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
