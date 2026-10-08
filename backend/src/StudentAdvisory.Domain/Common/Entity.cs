namespace StudentAdvisory.Domain.Common;

/// <summary>Guid kimlikli tüm varlıkların temeli. Id'ler zamana göre sıralı (v7) üretilir.</summary>
public abstract class Entity
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
}
