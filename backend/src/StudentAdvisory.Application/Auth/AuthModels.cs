using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Application.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record ForgotPasswordRequest(string Email);

/// <summary>E-postadaki bağlantıdan gelen kullanıcı kimliği ve token ile yeni şifre belirleme.</summary>
public sealed record ResetPasswordRequest(Guid UserId, string Token, string NewPassword);

public sealed record ConfirmEmailRequest(Guid UserId, string Token);

public sealed record ResendConfirmationRequest(string Email);

/// <summary>Admin/Öğrenci İşleri tarafından açılan hesabın davet bağlantısıyla şifre belirlemesi.</summary>
public sealed record AcceptInvitationRequest(Guid UserId, string Token, string NewPassword);

public sealed record UserInfo(Guid Id, string Email, string FullName, IReadOnlyList<string> Roles, bool MustChangePassword);

/// <summary>İstemciye dönen yanıt. Refresh token gövdede değil, httpOnly cookie'de gönderilir.</summary>
public sealed record AuthResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, UserInfo User);

/// <summary>Başarılı giriş/yenileme sonucunda oluşan oturum bilgileri.</summary>
public sealed record AuthSession(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserInfo User);

public static class AuthErrors
{
    public static readonly Error InvalidCredentials = Error.Unauthorized("auth.invalid_credentials", "E-posta veya şifre hatalı.");

    public static readonly Error LockedOut = Error.Locked(
        "auth.locked_out",
        "Çok sayıda hatalı şifre denemesi yapıldı. Hesabınız geçici olarak kilitlendi; lütfen bir süre sonra tekrar deneyin.");

    public static readonly Error EmailNotConfirmed = Error.Forbidden(
        "auth.email_not_confirmed",
        "E-posta adresiniz henüz doğrulanmadı. Gelen kutunuzdaki bağlantıya tıklayın veya doğrulama e-postasını yeniden isteyin.");

    public static readonly Error SessionExpired = Error.Unauthorized("auth.session_expired", "Oturumunuz sona erdi. Lütfen tekrar giriş yapın.");

    public static readonly Error InvalidCurrentPassword = Error.Validation("auth.invalid_current_password", "currentPassword", "Mevcut şifre hatalı.");

    public static readonly Error InvalidLink = Error.Validation(
        "auth.invalid_link",
        "Bağlantı geçersiz veya süresi dolmuş. Lütfen yeni bir bağlantı isteyin.");

    public static readonly Error InvitationAlreadyAccepted = Error.Conflict(
        "auth.invitation_already_accepted",
        "Bu davet zaten kullanılmış. Şifrenizi unuttuysanız şifre sıfırlamayı kullanın.");

    public static Error PasswordRejected(IReadOnlyList<string> messages, string field = "newPassword") =>
        new(ErrorType.Validation, "auth.password_rejected", string.Join(" ", messages))
        {
            FieldErrors = new Dictionary<string, string[]> { [field] = [.. messages] },
        };
}
