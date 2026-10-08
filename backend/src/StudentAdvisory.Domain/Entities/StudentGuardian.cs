using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Domain.Entities;

/// <summary>Öğrencinin velisi / acil durumda ulaşılacak kişisi. Öğrenci kaydının parçasıdır, tek başına yönetilmez.</summary>
public sealed class StudentGuardian : Entity
{
    private StudentGuardian()
    {
    }

    internal StudentGuardian(Guid studentId, int displayOrder, GuardianDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentException.ThrowIfNullOrWhiteSpace(details.FullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(details.Phone);

        StudentId = studentId;
        DisplayOrder = displayOrder;
        Relationship = details.Relationship;
        FullName = details.FullName.Trim();
        Phone = details.Phone.Trim();
        Email = string.IsNullOrWhiteSpace(details.Email) ? null : details.Email.Trim();
        IsEmergencyContact = details.IsEmergencyContact;
    }

    public Guid StudentId { get; private set; }

    /// <summary>Formda girildiği sıra.</summary>
    public int DisplayOrder { get; private set; }

    public GuardianRelationship Relationship { get; private set; }
    public string FullName { get; private set; } = null!;
    public string Phone { get; private set; } = null!;
    public string? Email { get; private set; }

    /// <summary>Acil durumda ilk aranacak kişi.</summary>
    public bool IsEmergencyContact { get; private set; }
}
