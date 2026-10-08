using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Domain.Entities;

/// <summary>Fakülte (ör. Mühendislik Fakültesi). Bölümler fakülteye bağlıdır.</summary>
public sealed class Faculty : Entity
{
    private Faculty()
    {
    }

    public Faculty(string name)
    {
        Rename(name);
    }

    public string Name { get; private set; } = null!;

    /// <summary>Pasif fakülteler yeni kayıt formlarında listelenmez; geçmiş kayıtlar korunur.</summary>
    public bool IsActive { get; private set; } = true;

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }

    public void SetActive(bool isActive) => IsActive = isActive;
}
