namespace StudentAdvisory.Application.Auth;

public interface IAuthService
{
    Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    /// <summary>Refresh token'ı tek kullanımlık olarak döndürür (eskisi iptal edilir, yenisi verilir).</summary>
    Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken cancellationToken);

    Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken);

    /// <summary>Şifreyi değiştirir, diğer tüm oturumları kapatır ve yeni bir oturum açar.</summary>
    Task<AuthResult> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken);

    Task<UserInfo?> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken);
}
