namespace StudentAdvisory.Application.Auth;

/// <summary>Access token (JWT) içindeki claim adları.</summary>
public static class AppClaimTypes
{
    public const string Subject = "sub";
    public const string Email = "email";
    public const string Name = "name";
    public const string Role = "role";

    /// <summary>İlk girişte şifresini değiştirmemiş kullanıcının token'ında "true" olarak bulunur.</summary>
    public const string MustChangePassword = "must_change_password";

    /// <summary>
    /// Oturum damgası: kullanıcının güvenlik damgasının (SecurityStamp) özeti. Şifre değişince, hesap
    /// pasifleşince veya roller değişince damga değişir ve eski token'lar her istekte yapılan kontrolle reddedilir.
    /// </summary>
    public const string SessionStamp = "sst";
}
