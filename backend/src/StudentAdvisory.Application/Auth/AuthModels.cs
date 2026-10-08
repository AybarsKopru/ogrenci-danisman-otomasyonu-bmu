namespace StudentAdvisory.Application.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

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

public enum AuthError
{
    None,
    InvalidCredentials,
    LockedOut,
    InvalidRefreshToken,
    InvalidCurrentPassword,
    PasswordRejected,
}

public sealed class AuthResult
{
    private AuthResult(AuthSession? session, AuthError error, IReadOnlyList<string> errors)
    {
        Session = session;
        Error = error;
        Errors = errors;
    }

    public AuthSession? Session { get; }
    public AuthError Error { get; }

    /// <summary>Şifre kurallarına uymayan yeni şifre gibi durumlarda kullanıcıya gösterilecek mesajlar.</summary>
    public IReadOnlyList<string> Errors { get; }

    public bool Succeeded => Session is not null;

    public static AuthResult Success(AuthSession session) => new(session, AuthError.None, []);

    public static AuthResult Failure(AuthError error, IReadOnlyList<string>? errors = null) => new(null, error, errors ?? []);
}
