using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Domain.Entities;

public sealed class Department : Entity
{
    private Department()
    {
    }

    public Department(Guid facultyId, string name, string code)
    {
        FacultyId = facultyId;
        Update(name, code);
    }

    public Guid FacultyId { get; private set; }
    public Faculty? Faculty { get; private set; }

    public string Name { get; private set; } = null!;

    /// <summary>Kısa kod (ör. "BLM"). Raporlarda ve öğrenci listelerinde kullanılır.</summary>
    public string Code { get; private set; } = null!;

    /// <summary>Pasif bölümler yeni kayıt formlarında listelenmez; geçmiş kayıtlar korunur.</summary>
    public bool IsActive { get; private set; } = true;

    public void Update(string name, string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Name = name.Trim();
        Code = code.Trim().ToUpperInvariant();
    }

    public void SetActive(bool isActive) => IsActive = isActive;
}
