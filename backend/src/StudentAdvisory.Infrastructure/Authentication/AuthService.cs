using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Infrastructure.Identity;
using StudentAdvisory.Infrastructure.Persistence;

namespace StudentAdvisory.Infrastructure.Authentication;

public sealed partial class AuthService(
    UserManager<ApplicationUser> userManager,
    AppDbContext db,
    TokenService tokenService,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider timeProvider,
    ILogger<AuthService> logger) : IAuthService
{
    // Yenilenmiş (kullanılmış) bir token bu süre içinde tekrar gelirse yalnızca reddedilir.
    // Aynı anda açık iki sekme aynı token'la yenileme yaptığında kullanıcının tüm oturumları düşmesin diye.
    // Bu süreden sonra tekrar gelirse token çalınmış sayılır ve kullanıcının tüm oturumları kapatılır.
    private static readonly TimeSpan ReuseGracePeriod = TimeSpan.FromSeconds(30);

    // Kayıtlı olmayan e-postalarda da şifre doğrulaması kadar zaman harcamak için kullanılır.
    private static readonly ApplicationUser DummyUser = new();
    private static string? s_dummyPasswordHash;

    public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
        {
            // Yanıt süresinden e-postanın kayıtlı olup olmadığı anlaşılmasın
            s_dummyPasswordHash ??= userManager.PasswordHasher.HashPassword(DummyUser, Guid.NewGuid().ToString());
            userManager.PasswordHasher.VerifyHashedPassword(DummyUser, s_dummyPasswordHash, request.Password);
            return AuthResult.Failure(AuthError.InvalidCredentials);
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return AuthResult.Failure(AuthError.LockedOut);
        }

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await userManager.AccessFailedAsync(user);
            LogLoginFailed(logger, user.Id);
            return await userManager.IsLockedOutAsync(user)
                ? AuthResult.Failure(AuthError.LockedOut)
                : AuthResult.Failure(AuthError.InvalidCredentials);
        }

        // Pasif hesap kontrolü şifre doğrulandıktan sonra: şifreyi bilmeyen biri hesabın pasif olduğunu öğrenemez
        if (!user.IsActive)
        {
            return AuthResult.Failure(AuthError.InvalidCredentials);
        }

        await userManager.ResetAccessFailedCountAsync(user);

        var now = timeProvider.GetUtcNow();
        await db.RefreshTokens
            .Where(t => t.UserId == user.Id && t.ExpiresAt < now)
            .ExecuteDeleteAsync(cancellationToken);

        var (refreshToken, refreshTokenValue) = NewRefreshToken(user.Id, now);
        db.RefreshTokens.Add(refreshToken);
        await db.SaveChangesAsync(cancellationToken);

        LogLoginSucceeded(logger, user.Id);
        return AuthResult.Success(await BuildSessionAsync(user, refreshToken, refreshTokenValue));
    }

    public async Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return AuthResult.Failure(AuthError.InvalidRefreshToken);
        }

        var tokenHash = TokenService.HashRefreshToken(refreshToken);
        var stored = await db.RefreshTokens.AsNoTracking()
            .SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
        if (stored is null)
        {
            return AuthResult.Failure(AuthError.InvalidRefreshToken);
        }

        var now = timeProvider.GetUtcNow();
        if (stored.RevokedAt is { } revokedAt)
        {
            if (stored.ReplacedByTokenId is not null && now - revokedAt > ReuseGracePeriod)
            {
                LogRefreshTokenReuse(logger, stored.UserId);
                await RevokeAllAsync(stored.UserId, now, cancellationToken);
            }

            return AuthResult.Failure(AuthError.InvalidRefreshToken);
        }

        if (stored.ExpiresAt <= now)
        {
            return AuthResult.Failure(AuthError.InvalidRefreshToken);
        }

        var user = await userManager.FindByIdAsync(stored.UserId.ToString());
        if (user is null || !user.IsActive || await userManager.IsLockedOutAsync(user))
        {
            await RevokeAllAsync(stored.UserId, now, cancellationToken);
            return AuthResult.Failure(AuthError.InvalidRefreshToken);
        }

        var (newToken, newTokenValue) = NewRefreshToken(user.Id, now);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Eski token'ı yalnızca hâlâ aktifse iptal et. Aynı anda gelen ikinci istek 0 satır günceller ve reddedilir.
        var rotated = await db.RefreshTokens
            .Where(t => t.Id == stored.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(
                s => s.SetProperty(t => t.RevokedAt, now).SetProperty(t => t.ReplacedByTokenId, newToken.Id),
                cancellationToken);
        if (rotated == 0)
        {
            return AuthResult.Failure(AuthError.InvalidRefreshToken);
        }

        db.RefreshTokens.Add(newToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return AuthResult.Success(await BuildSessionAsync(user, newToken, newTokenValue));
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var tokenHash = TokenService.HashRefreshToken(refreshToken);
        var now = timeProvider.GetUtcNow();
        await db.RefreshTokens
            .Where(t => t.TokenHash == tokenHash && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
    }

    public async Task<AuthResult> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive)
        {
            return AuthResult.Failure(AuthError.InvalidCredentials);
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return AuthResult.Failure(AuthError.LockedOut);
        }

        // Yanlış mevcut şifre denemeleri de kilitleme sayacına eklenir (çalınmış token ile şifre tahminine karşı)
        if (!await userManager.CheckPasswordAsync(user, request.CurrentPassword))
        {
            await userManager.AccessFailedAsync(user);
            return AuthResult.Failure(AuthError.InvalidCurrentPassword);
        }

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            return AuthResult.Failure(AuthError.PasswordRejected, [.. result.Errors.Select(e => e.Description)]);
        }

        user.MustChangePassword = false;
        var updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            throw new InvalidOperationException($"Kullanıcı {user.Id} güncellenemedi.");
        }

        await userManager.ResetAccessFailedCountAsync(user);

        // Şifre değişince diğer cihazlardaki tüm oturumlar kapanır
        var now = timeProvider.GetUtcNow();
        await RevokeAllAsync(user.Id, now, cancellationToken);

        var (refreshToken, refreshTokenValue) = NewRefreshToken(user.Id, now);
        db.RefreshTokens.Add(refreshToken);
        await db.SaveChangesAsync(cancellationToken);

        LogPasswordChanged(logger, user.Id);
        return AuthResult.Success(await BuildSessionAsync(user, refreshToken, refreshTokenValue));
    }

    public async Task<UserInfo?> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive)
        {
            return null;
        }

        return ToUserInfo(user, await userManager.GetRolesAsync(user));
    }

    private (RefreshToken Entity, string Value) NewRefreshToken(Guid userId, DateTimeOffset now)
    {
        var value = TokenService.GenerateRefreshToken();
        var entity = new RefreshToken(
            userId,
            TokenService.HashRefreshToken(value),
            now,
            now.AddDays(jwtOptions.Value.RefreshTokenDays));
        return (entity, value);
    }

    private async Task<AuthSession> BuildSessionAsync(ApplicationUser user, RefreshToken refreshToken, string refreshTokenValue)
    {
        var roles = await userManager.GetRolesAsync(user);
        var (accessToken, accessTokenExpiresAt) = tokenService.CreateAccessToken(user, roles);
        return new AuthSession(accessToken, accessTokenExpiresAt, refreshTokenValue, refreshToken.ExpiresAt, ToUserInfo(user, roles));
    }

    private Task<int> RevokeAllAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);

    private static UserInfo ToUserInfo(ApplicationUser user, IList<string> roles) =>
        new(user.Id, user.Email ?? string.Empty, user.FullName, [.. roles], user.MustChangePassword);

    [LoggerMessage(Level = LogLevel.Information, Message = "Kullanıcı {UserId} giriş yaptı")]
    private static partial void LogLoginSucceeded(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kullanıcı {UserId} için hatalı şifre denemesi")]
    private static partial void LogLoginFailed(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kullanıcı {UserId} için kullanılmış refresh token tekrar gönderildi; tüm oturumları kapatıldı")]
    private static partial void LogRefreshTokenReuse(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Kullanıcı {UserId} şifresini değiştirdi")]
    private static partial void LogPasswordChanged(ILogger logger, Guid userId);
}
