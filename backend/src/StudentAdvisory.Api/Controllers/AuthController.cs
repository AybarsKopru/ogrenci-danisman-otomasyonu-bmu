using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Auth;

namespace StudentAdvisory.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    /// <summary>E-posta ve şifreyle giriş. Access token gövdede, refresh token httpOnly cookie'de döner.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status423Locked)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await authService.LoginAsync(request, cancellationToken));

    /// <summary>Cookie'deki refresh token ile yeni access token alır (refresh token da yenilenir).</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken cancellationToken)
    {
        var result = await authService.RefreshAsync(Request.Cookies[RefreshTokenCookie.Name], cancellationToken);
        if (!result.Succeeded)
        {
            RefreshTokenCookie.Delete(Response);
        }

        return ToActionResult(result);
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
        ToActionResult(await authService.ChangePasswordAsync(User.GetUserId(), request, cancellationToken));

    /// <summary>Giriş yapmış kullanıcının bilgileri ve rolleri.</summary>
    [HttpGet("me")]
    [Authorize(Policy = Policies.AllowPendingPasswordChange)]
    [ProducesResponseType<UserInfo>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserInfo>> Me(CancellationToken cancellationToken)
    {
        var user = await authService.GetCurrentUserAsync(User.GetUserId(), cancellationToken);
        return user is null ? Unauthorized() : user;
    }

    private ActionResult<AuthResponse> ToActionResult(AuthResult result)
    {
        if (result.Session is { } session)
        {
            RefreshTokenCookie.Append(Response, session.RefreshToken, session.RefreshTokenExpiresAt);
            return new AuthResponse(session.AccessToken, session.AccessTokenExpiresAt, session.User);
        }

        switch (result.Error)
        {
            case AuthError.LockedOut:
                return Problem(
                    statusCode: StatusCodes.Status423Locked,
                    title: "Hesap geçici olarak kilitlendi",
                    detail: "Çok sayıda hatalı şifre denemesi yapıldı. Lütfen bir süre sonra tekrar deneyin.");

            case AuthError.InvalidRefreshToken:
                return Problem(
                    statusCode: StatusCodes.Status401Unauthorized,
                    title: "Oturum sona erdi",
                    detail: "Lütfen tekrar giriş yapın.");

            case AuthError.InvalidCurrentPassword:
                ModelState.AddModelError("currentPassword", "Mevcut şifre hatalı.");
                return ValidationProblem(ModelState);

            case AuthError.PasswordRejected:
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("newPassword", error);
                }

                return ValidationProblem(ModelState);

            default:
                return Problem(
                    statusCode: StatusCodes.Status401Unauthorized,
                    title: "Giriş başarısız",
                    detail: "E-posta veya şifre hatalı.");
        }
    }
}
