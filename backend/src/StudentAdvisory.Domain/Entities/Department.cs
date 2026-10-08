using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Domain.Entities;

public sealed class Department : Entity
{
    private Department()
    {
    }

    public Department(string name)
    {
        Rename(name);
    }

    public string Name { get; private set; } = null!;

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }
}
