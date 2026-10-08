namespace StudentAdvisory.Domain.Common;

/// <summary>Oluşturulma/güncellenme zamanları kayıt sırasında veritabanı katmanı tarafından otomatik doldurulur.</summary>
public interface IHasTimestamps
{
    DateTimeOffset CreatedAt { get; }
    DateTimeOffset UpdatedAt { get; }
}
