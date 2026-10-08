using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StudentAdvisory.Api.Http;
using StudentAdvisory.Application.Registration;

namespace StudentAdvisory.Api.Controllers;

/// <summary>Giriş yapmadan erişilebilen uç noktalar: öğrenci kaydı ve KVKK aydınlatma metni.</summary>
[ApiController]
[Route("api/v1")]
[AllowAnonymous]
public sealed class PublicController(RegistrationService registrationService, PrivacyNoticeProvider privacyNotice) : ControllerBase
{
    /// <summary>
    /// Öğrencinin sisteme kendisinin kayıt olması. Ardından e-posta doğrulama bağlantısı gönderilir;
    /// kayıt Öğrenci İşleri onayından sonra etkinleşir.
    /// </summary>
    [HttpPost("registrations")]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType<RegistrationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RegistrationResponse>> Register(RegisterStudentRequest request, CancellationToken cancellationToken)
    {
        var result = await registrationService.RegisterAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.Failure(result.Error!);
    }

    /// <summary>Kayıt formunda gösterilen ve onaylanan KVKK aydınlatma metni.</summary>
    [HttpGet("legal/kvkk")]
    [ProducesResponseType<PrivacyNoticeDto>(StatusCodes.Status200OK)]
    public ActionResult<PrivacyNoticeDto> PrivacyNotice() => privacyNotice.Get();
}
