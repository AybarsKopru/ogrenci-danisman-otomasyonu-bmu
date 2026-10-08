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
}
