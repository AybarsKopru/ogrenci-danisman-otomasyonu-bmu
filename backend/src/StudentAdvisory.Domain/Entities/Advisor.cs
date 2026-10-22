using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Domain.Entities;

/// <summary>Danışman öğretim elemanı. Hesabı Admin açar; ofis ve görüşme saatlerini danışman kendisi günceller.</summary>
public sealed class Advisor : TrashableEntity, IHasTimestamps
{
    private Advisor()
    {
    }

    public Advisor(Guid userId, string email, AcademicTitle title, string firstName, string lastName, Guid departmentId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        UserId = userId;
        Email = email.Trim();
        UpdateProfile(title, firstName, lastName, departmentId);
    }

    /// <summary>Danışmanın giriş hesabı.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Kurumsal e-posta (giriş e-postasıyla aynıdır).</summary>
    public string Email { get; private set; } = null!;

    public AcademicTitle Title { get; private set; }
    public string FirstName { get; private set; } = null!;
    public string LastName { get; private set; } = null!;

    public Guid DepartmentId { get; private set; }
    public Department? Department { get; private set; }

    /// <summary>Ofis / dahili telefon.</summary>
    public string? OfficePhone { get; private set; }

    /// <summary>Ofis yeri (ör. "B Blok, 214").</summary>
    public string? OfficeLocation { get; private set; }

    /// <summary>Öğrenci görüşme saatleri (ör. "Salı 14:00-16:00").</summary>
    public string? OfficeHours { get; private set; }

    public string SearchText { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public uint Version { get; private set; }

    public string FullName => $"{Title.ToDisplayName()} {FirstName} {LastName}";

    public void UpdateProfile(AcademicTitle title, string firstName, string lastName, Guid departmentId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(lastName);
        Title = title;
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        DepartmentId = departmentId;
        SearchText = Common.SearchText.Fold(FirstName, LastName, Email);
    }

    public void UpdateContactInfo(string? officePhone, string? officeLocation, string? officeHours)
    {
        OfficePhone = NullIfEmpty(officePhone);
        OfficeLocation = NullIfEmpty(officeLocation);
        OfficeHours = NullIfEmpty(officeHours);
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
