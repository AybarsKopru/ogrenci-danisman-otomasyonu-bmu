namespace StudentAdvisory.Domain.Entities;

/// <summary>Kimlik bilgileri. Kayıt onaylandıktan sonra öğrenci tarafından değiştirilemez.</summary>
public sealed record PersonalDetails(
    string FirstName,
    string LastName,
    string NationalId,
    DateOnly BirthDate,
    string? BirthPlace,
    Gender Gender,
    string Nationality);

/// <summary>Okul bilgileri. Kayıt onaylandıktan sonra yalnızca Öğrenci İşleri değiştirebilir.</summary>
public sealed record SchoolDetails(
    string StudentNumber,
    Guid DepartmentId,
    int ClassYear,
    DateOnly EnrollmentDate);

/// <summary>İletişim ve adres bilgileri. Öğrenci her zaman güncelleyebilir.</summary>
public sealed record ContactDetails(
    string? Phone,
    string? City,
    string? District,
    string? AddressLine,
    string? PostalCode);

/// <summary>Veli / acil durumda ulaşılacak kişi.</summary>
public sealed record GuardianDetails(
    GuardianRelationship Relationship,
    string FullName,
    string Phone,
    string? Email,
    bool IsEmergencyContact);
