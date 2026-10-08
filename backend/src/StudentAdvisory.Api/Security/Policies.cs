namespace StudentAdvisory.Api.Security;

/// <summary>
/// Yetkilendirme politikaları. Varsayılan kural (politika adı verilmeyen tüm uç noktalar):
/// giriş yapmış ve ilk girişteyse şifresini değiştirmiş olmak. Rol kontrolü yalnızca ilk kapıdır;
/// "danışman yalnızca kendi öğrencisini görür" gibi kayıt bazlı kontroller iş katmanında yapılır.
/// </summary>
public static class Policies
{
    /// <summary>Şifresini henüz değiştirmemiş kullanıcının da erişebildiği uç noktalar (şifre değiştirme, profil).</summary>
    public const string AllowPendingPasswordChange = nameof(AllowPendingPasswordChange);

    /// <summary>Kullanıcı yönetimi, fakülte/bölüm tanımları, danışman hesapları.</summary>
    public const string AdminOnly = nameof(AdminOnly);

    /// <summary>Öğrenci ekleme/güncelleme, kayıt onayı, danışman atama/aktarma (Admin + Okul Yetkilisi).</summary>
    public const string ManageStudents = nameof(ManageStudents);

    /// <summary>Öğrenci bilgilerini görüntüleme (Admin + Okul Yetkilisi tümünü, danışman yalnızca kendi öğrencilerini).</summary>
    public const string ViewStudents = nameof(ViewStudents);

    public const string AdvisorOnly = nameof(AdvisorOnly);

    public const string StudentOnly = nameof(StudentOnly);
}
