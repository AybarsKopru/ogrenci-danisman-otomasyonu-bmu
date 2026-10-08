using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Email;
using StudentAdvisory.Infrastructure.Identity;
using StudentAdvisory.Infrastructure.Persistence;

namespace StudentAdvisory.Infrastructure.Authentication;

public sealed partial class AuthService(
    UserManager<ApplicationUser> userManager,
    AppDbContext db,
    TokenService tokenService,
    SessionValidator sessions,
    IAccountNotifier notifier,
    IAuditLog auditLog,
    IAuditContext auditContext,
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

    public async Task<Result<AuthSession>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
        {
            // Yanıt süresinden e-postanın kayıtlı olup olmadığı anlaşılmasın
            s_dummyPasswordHash ??= userManager.PasswordHasher.HashPassword(DummyUser, Guid.NewGuid().ToString());
            userManager.PasswordHasher.VerifyHashedPassword(DummyUser, s_dummyPasswordHash, request.Password);
            await LogSecurityAsync(AuditActions.LoginFailed, null, new { email = request.Email, reason = "unknown_email" }, cancellationToken);
            return AuthErrors.InvalidCredentials;
        }

        auditContext.ActAs(user.Id);
        if (await userManager.IsLockedOutAsync(user))
        {
            await LogSecurityAsync(AuditActions.LoginFailed, user.Id, new { reason = "locked_out" }, cancellationToken);
            return AuthErrors.LockedOut;
        }

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await userManager.AccessFailedAsync(user);
            LogLoginFailed(logger, user.Id);
            await LogSecurityAsync(AuditActions.LoginFailed, user.Id, new { reason = "wrong_password" }, cancellationToken);
            if (await userManager.IsLockedOutAsync(user))
            {
                await LogSecurityAsync(AuditActions.LockedOut, user.Id, new { until = user.LockoutEnd }, cancellationToken);
                return AuthErrors.LockedOut;
            }

            return AuthErrors.InvalidCredentials;
        }

        // Pasif hesap ve e-posta kontrolü şifre doğrulandıktan sonra: şifreyi bilmeyen biri hesap durumunu öğrenemez
        if (!user.IsActive)
        {
            await LogSecurityAsync(AuditActions.LoginFailed, user.Id, new { reason = "inactive_account" }, cancellationToken);
            return AuthErrors.InvalidCredentials;
        }

        if (!user.EmailConfirmed)
        {
            await LogSecurityAsync(AuditActions.LoginFailed, user.Id, new { reason = "email_not_confirmed" }, cancellationToken);
            return AuthErrors.EmailNotConfirmed;
        }

        await userManager.ResetAccessFailedCountAsync(user);

        var now = timeProvider.GetUtcNow();
        user.LastLoginAt = now;
        await userManager.UpdateAsync(user);

        await db.RefreshTokens
            .Where(t => t.UserId == user.Id && t.ExpiresAt < now)
            .ExecuteDeleteAsync(cancellationToken);

        LogLoginSucceeded(logger, user.Id);
        RecordSecurity(AuditActions.LoginSucceeded, user.Id);
        return await IssueSessionAsync(user, cancellationToken);
    }

    public async Task<Result<AuthSession>> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return AuthErrors.SessionExpired;
        }

        var tokenHash = TokenService.HashRefreshToken(refreshToken);
        var stored = await db.RefreshTokens.AsNoTracking()
            .SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
        if (stored is null)
        {
            return AuthErrors.SessionExpired;
        }

        var now = timeProvider.GetUtcNow();
        if (stored.RevokedAt is { } revokedAt)
        {
            if (stored.ReplacedByTokenId is not null && now - revokedAt > ReuseGracePeriod)
            {
                LogRefreshTokenReuse(logger, stored.UserId);
                await db.RevokeAllRefreshTokensAsync(stored.UserId, now, cancellationToken);
                await LogSecurityAsync(AuditActions.SessionTheftSuspected, stored.UserId, null, cancellationToken);
            }

            return AuthErrors.SessionExpired;
        }

        if (stored.ExpiresAt <= now)
        {
            return AuthErrors.SessionExpired;
        }

        var user = await userManager.FindByIdAsync(stored.UserId.ToString());
        if (user is null || !user.IsActive || await userManager.IsLockedOutAsync(user))
        {
            await db.RevokeAllRefreshTokensAsync(stored.UserId, now, cancellationToken);
            return AuthErrors.SessionExpired;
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
            return AuthErrors.SessionExpired;
        }

        db.RefreshTokens.Add(newToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await BuildSessionAsync(user, newToken, newTokenValue);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var tokenHash = TokenService.HashRefreshToken(refreshToken);
        var now = timeProvider.GetUtcNow();
        var userId = await db.RefreshTokens
            .Where(t => t.TokenHash == tokenHash && t.RevokedAt == null)
            .Select(t => (Guid?)t.UserId)
            .FirstOrDefaultAsync(cancellationToken);
        if (userId is null)
        {
            return;
        }

        await db.RefreshTokens
            .Where(t => t.TokenHash == tokenHash && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
        await LogSecurityAsync(AuditActions.Logout, userId, null, cancellationToken);
    }

    public async Task<Result<AuthSession>> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive)
        {
            return AuthErrors.InvalidCredentials;
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return AuthErrors.LockedOut;
        }

        // Yanlış mevcut şifre denemeleri de kilitleme sayacına eklenir (çalınmış token ile şifre tahminine karşı)
        if (!await userManager.CheckPasswordAsync(user, request.CurrentPassword))
        {
            await userManager.AccessFailedAsync(user);
            await LogSecurityAsync(AuditActions.PasswordChangeFailed, user.Id, new { reason = "wrong_current_password" }, cancellationToken);
            return AuthErrors.InvalidCurrentPassword;
        }

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            return AuthErrors.PasswordRejected([.. result.Errors.Select(e => e.Description)]);
        }

        user.MustChangePassword = false;
        await EnsureSucceededAsync(userManager.UpdateAsync(user), user.Id);
        await userManager.ResetAccessFailedCountAsync(user);

        // Şifre değişince diğer cihazlardaki tüm oturumlar kapanır
        await EndAllSessionsAsync(user.Id, cancellationToken);

        LogPasswordChanged(logger, user.Id);
        RecordSecurity(AuditActions.PasswordChanged, user.Id);
        return await IssueSessionAsync(user, cancellationToken);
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

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is not { IsActive: true })
        {
            await LogSecurityAsync(AuditActions.PasswordResetRequested, user?.Id, new { email = request.Email, sent = false }, cancellationToken);
            return;
        }

        await notifier.QueuePasswordResetAsync(user.Id, cancellationToken);
        RecordSecurity(AuditActions.PasswordResetRequested, user.Id, new { sent = true });
        await db.SaveChangesAsync(cancellationToken);
        LogPasswordResetRequested(logger, user.Id);
    }

    public async Task<Result> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userManager.FindByIdAsync(request.UserId.ToString());
        var token = AccountNotifier.DecodeToken(request.Token);
        if (user is not { IsActive: true } || token is null)
        {
            return AuthErrors.InvalidLink;
        }

        auditContext.ActAs(user.Id);
        var result = await userManager.ResetPasswordAsync(user, token, request.NewPassword);
        if (!result.Succeeded)
        {
            return result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken))
                ? AuthErrors.InvalidLink
                : AuthErrors.PasswordRejected([.. result.Errors.Select(e => e.Description)]);
        }

        // Bağlantıya tıklayabildiği için e-posta adresi de doğrulanmış olur; kilit kaldırılır
        user.EmailConfirmed = true;
        user.MustChangePassword = false;
        await EnsureSucceededAsync(userManager.UpdateAsync(user), user.Id);
        await userManager.ResetAccessFailedCountAsync(user);
        await userManager.SetLockoutEndDateAsync(user, null);
        await EndAllSessionsAsync(user.Id, cancellationToken);

        LogPasswordReset(logger, user.Id);
        await LogSecurityAsync(AuditActions.PasswordReset, user.Id, null, cancellationToken);
        return Result.Success();
    }

    public async Task<Result> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userManager.FindByIdAsync(request.UserId.ToString());
        var token = AccountNotifier.DecodeToken(request.Token);
        if (user is null || token is null)
        {
            return AuthErrors.InvalidLink;
        }

        if (user.EmailConfirmed)
        {
            return Result.Success();
        }

        auditContext.ActAs(user.Id);
        var result = await userManager.ConfirmEmailAsync(user, token);
        if (!result.Succeeded)
        {
            return AuthErrors.InvalidLink;
        }

        await LogSecurityAsync(AuditActions.EmailConfirmed, user.Id, null, cancellationToken);
        return Result.Success();
    }

    public async Task ResendEmailConfirmationAsync(ResendConfirmationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is not { IsActive: true, EmailConfirmed: false } || !await userManager.HasPasswordAsync(user))
        {
            return;
        }

        await notifier.QueueEmailConfirmationAsync(user.Id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Result<AuthSession>> AcceptInvitationAsync(AcceptInvitationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userManager.FindByIdAsync(request.UserId.ToString());
        var token = AccountNotifier.DecodeToken(request.Token);
        if (user is not { IsActive: true } || token is null
            || !await userManager.VerifyUserTokenAsync(user, TokenProviderNames.Invitation, TokenProviderNames.InvitationPurpose, token))
        {
            return AuthErrors.InvalidLink;
        }

        if (await userManager.HasPasswordAsync(user))
        {
            return AuthErrors.InvitationAlreadyAccepted;
        }

        auditContext.ActAs(user.Id);
        var added = await userManager.AddPasswordAsync(user, request.NewPassword);
        if (!added.Succeeded)
        {
            return AuthErrors.PasswordRejected([.. added.Errors.Select(e => e.Description)]);
        }

        user.EmailConfirmed = true;
        user.LastLoginAt = timeProvider.GetUtcNow();
        await EnsureSucceededAsync(userManager.UpdateAsync(user), user.Id);
        sessions.Invalidate(user.Id);

        LogInvitationAccepted(logger, user.Id);
        RecordSecurity(AuditActions.InvitationAccepted, user.Id);
        return await IssueSessionAsync(user, cancellationToken);
    }

    private async Task<AuthSession> IssueSessionAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var (refreshToken, refreshTokenValue) = NewRefreshToken(user.Id, timeProvider.GetUtcNow());
        db.RefreshTokens.Add(refreshToken);
        await db.SaveChangesAsync(cancellationToken);
        return await BuildSessionAsync(user, refreshToken, refreshTokenValue);
    }

    private async Task EndAllSessionsAsync(Guid userId, CancellationToken cancellationToken)
    {
        await db.RevokeAllRefreshTokensAsync(userId, timeProvider.GetUtcNow(), cancellationToken);
        sessions.Invalidate(userId);
    }

    /// <summary>Güvenlik olayını ekler; sonraki SaveChanges ile kaydedilir.</summary>
    private void RecordSecurity(string action, Guid userId, object? details = null) =>
        auditLog.Record(new AuditEvent(AuditCategory.Security, action, "Auth", userId.ToString(), Details: details, UserId: userId));

    /// <summary>Güvenlik olayını hemen kaydeder.</summary>
    private Task LogSecurityAsync(string action, Guid? userId, object? details, CancellationToken cancellationToken) =>
        auditLog.WriteAsync(
            new AuditEvent(AuditCategory.Security, action, "Auth", userId?.ToString() ?? "-", Details: details, UserId: userId),
            cancellationToken);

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

    private static async Task EnsureSucceededAsync(Task<IdentityResult> operation, Guid userId)
    {
        var result = await operation;
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Kullanıcı {userId} güncellenemedi: {string.Join(" ", result.Errors.Select(e => e.Description))}");
        }
    }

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

    [LoggerMessage(Level = LogLevel.Information, Message = "Kullanıcı {UserId} için şifre sıfırlama bağlantısı istendi")]
    private static partial void LogPasswordResetRequested(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Kullanıcı {UserId} şifresini e-postadaki bağlantıyla sıfırladı")]
    private static partial void LogPasswordReset(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Kullanıcı {UserId} daveti kabul edip şifresini belirledi")]
    private static partial void LogInvitationAccepted(ILogger logger, Guid userId);
}
