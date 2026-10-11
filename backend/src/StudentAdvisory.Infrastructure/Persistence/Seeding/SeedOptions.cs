namespace StudentAdvisory.Infrastructure.Persistence.Seeding;

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    /// <summary>Sistemde hiç Admin yoksa bu bilgilerle ilk Admin hesabı açılır (ilk girişte şifre değiştirilir).</summary>
    public string? AdminEmail { get; set; }

    public string? AdminPassword { get; set; }

    public string AdminFullName { get; set; } = "Sistem Yöneticisi";

    /// <summary>
    /// Örnek bölüm/danışman/öğrenci yükler (yerel deneme ve canlı demo sistemi). Yalnızca sahte veridir;
    /// okul gerçek kullanıma geçince kapatılır. Veritabanında fakülte varsa hiçbir şey yapmaz.
    /// </summary>
    public bool DemoData { get; set; }

    /// <summary>Demo hesaplarının ortak şifresi.</summary>
    public string? DemoPassword { get; set; }
}
