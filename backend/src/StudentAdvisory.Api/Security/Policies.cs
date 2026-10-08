namespace StudentAdvisory.Api.Security;

/// <summary>
/// Yetkilendirme politikaları. Varsayılan kural (politika adı verilmeyen tüm uç noktalar):
/// giriş yapmış ve ilk girişteyse şifresini değiştirmiş olmak.
/// </summary>
public static class Policies
{
    /// <summary>Şifresini henüz değiştirmemiş kullanıcının da erişebildiği uç noktalar (şifre değiştirme, profil).</summary>
    public const string AllowPendingPasswordChange = nameof(AllowPendingPasswordChange);

    /// <summary>Kullanıcı yönetimi, sistem ayarları ve log dashboard'u.</summary>
    public const string AdminOnly = nameof(AdminOnly);

    /// <summary>Öğrenci ekleme ve öğrenci ↔ danışman atama/aktarma (Admin + Okul Yetkilisi).</summary>
    public const string ManageStudents = nameof(ManageStudents);

    public const string AdvisorOnly = nameof(AdvisorOnly);

    public const string StudentOnly = nameof(StudentOnly);
}
