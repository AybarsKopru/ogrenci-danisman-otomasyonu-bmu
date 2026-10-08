using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Application.Auth;

public interface IAuthService
{
    Task<Result<AuthSession>> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    /// <summary>Refresh token'ı tek kullanımlık olarak döndürür (eskisi iptal edilir, yenisi verilir).</summary>
    Task<Result<AuthSession>> RefreshAsync(string? refreshToken, CancellationToken cancellationToken);

    Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken);

    /// <summary>Şifreyi değiştirir, diğer tüm oturumları kapatır ve yeni bir oturum açar.</summary>
    Task<Result<AuthSession>> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken);

    Task<UserInfo?> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Şifre sıfırlama bağlantısı gönderir. E-posta kayıtlı olsun olmasın aynı yanıt verilir
    /// (kayıtlı e-postalar bu yolla öğrenilemesin).
    /// </summary>
    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken);

    Task<Result> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken);

    Task<Result> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken);

    /// <summary>Doğrulama e-postasını yeniden gönderir. Her durumda aynı yanıt verilir.</summary>
    Task ResendEmailConfirmationAsync(ResendConfirmationRequest request, CancellationToken cancellationToken);

    /// <summary>Davet bağlantısıyla şifre belirler, e-postayı doğrulanmış sayar ve oturum açar.</summary>
    Task<Result<AuthSession>> AcceptInvitationAsync(AcceptInvitationRequest request, CancellationToken cancellationToken);
}
