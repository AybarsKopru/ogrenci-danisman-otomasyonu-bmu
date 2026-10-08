using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StudentAdvisory.Api.Http;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    /// <summary>E-posta ve şifreyle giriş. Access token gövdede, refresh token httpOnly cookie'de döner.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken) =>
        ToSessionResponse(await authService.LoginAsync(request, cancellationToken));

    /// <summary>Cookie'deki refresh token ile yeni access token alır (refresh token da yenilenir).</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken cancellationToken)
    {
        var result = await authService.RefreshAsync(Request.Cookies[RefreshTokenCookie.Name], cancellationToken);
        if (!result.IsSuccess)
        {
            RefreshTokenCookie.Delete(Response);
        }

        return ToSessionResponse(result);
    }

    /// <summary>Oturumu kapatır: refresh token iptal edilir ve cookie silinir.</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(Request.Cookies[RefreshTokenCookie.Name], cancellationToken);
        RefreshTokenCookie.Delete(Response);
        return NoContent();
    }

    /// <summary>Şifre değiştirme. İlk girişte zorunlu; başarılı olunca diğer tüm oturumlar kapanır.</summary>
    [HttpPost("change-password")]
    [Authorize(Policy = Policies.AllowPendingPasswordChange)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AuthResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken) =>
        ToSessionResponse(await authService.ChangePasswordAsync(User.GetUserId(), request, cancellationToken));

    /// <summary>Giriş yapmış kullanıcının bilgileri ve rolleri.</summary>
    [HttpGet("me")]
    [Authorize(Policy = Policies.AllowPendingPasswordChange)]
    [ProducesResponseType<UserInfo>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserInfo>> Me(CancellationToken cancellationToken)
    {
        var user = await authService.GetCurrentUserAsync(User.GetUserId(), cancellationToken);
        if (user is null)
        {
            return this.Failure(AuthErrors.SessionExpired);
        }

        return user;
    }

    /// <summary>
    /// Şifre sıfırlama bağlantısı ister. E-posta kayıtlı olsun olmasın aynı yanıt döner
    /// (kayıtlı e-postalar bu yolla öğrenilemez).
    /// </summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await authService.ForgotPasswordAsync(request, cancellationToken);
        return Accepted(new { message = "E-posta adresi kayıtlıysa şifre sıfırlama bağlantısı gönderildi." });
    }

    /// <summary>E-postadaki bağlantıyla yeni şifre belirler. Tüm açık oturumlar kapanır.</summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken) =>
        this.ToNoContent(await authService.ResetPasswordAsync(request, cancellationToken));

    /// <summary>E-postadaki bağlantıyla e-posta adresini doğrular.</summary>
    [HttpPost("confirm-email")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailRequest request, CancellationToken cancellationToken) =>
        this.ToNoContent(await authService.ConfirmEmailAsync(request, cancellationToken));

    /// <summary>Doğrulama e-postasını yeniden gönderir. E-posta kayıtlı olsun olmasın aynı yanıt döner.</summary>
    [HttpPost("resend-confirmation")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ResendConfirmation(ResendConfirmationRequest request, CancellationToken cancellationToken)
    {
        await authService.ResendEmailConfirmationAsync(request, cancellationToken);
        return Accepted(new { message = "E-posta adresi kayıtlı ve henüz doğrulanmamışsa yeni bir doğrulama bağlantısı gönderildi." });
    }

    /// <summary>Davet bağlantısıyla şifre belirler ve oturum açar.</summary>
    [HttpPost("accept-invitation")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AuthResponse>> AcceptInvitation(AcceptInvitationRequest request, CancellationToken cancellationToken) =>
        ToSessionResponse(await authService.AcceptInvitationAsync(request, cancellationToken));

    private ActionResult<AuthResponse> ToSessionResponse(Result<AuthSession> result)
    {
        if (!result.IsSuccess)
        {
            return this.Failure(result.Error!);
        }

        var session = result.Value;
        RefreshTokenCookie.Append(Response, session.RefreshToken, session.RefreshTokenExpiresAt);
        return new AuthResponse(session.AccessToken, session.AccessTokenExpiresAt, session.User);
    }
}
