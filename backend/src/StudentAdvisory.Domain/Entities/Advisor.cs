using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Domain.Entities;

public sealed class Advisor : Entity, IHasTimestamps
{
    private Advisor()
    {
    }

    public Advisor(Guid userId, string title, string firstName, string lastName, Guid departmentId)
    {
        UserId = userId;
        UpdateProfile(title, firstName, lastName, departmentId);
    }

    /// <summary>Danışmanın giriş hesabı.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Unvan (ör. "Dr. Öğr. Üyesi").</summary>
    public string Title { get; private set; } = null!;

    public string FirstName { get; private set; } = null!;
    public string LastName { get; private set; } = null!;

    public Guid DepartmentId { get; private set; }
    public Department? Department { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public string FullName => $"{Title} {FirstName} {LastName}";

    public void UpdateProfile(string title, string firstName, string lastName, Guid departmentId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(lastName);
        Title = title.Trim();
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        DepartmentId = departmentId;
    }
}
