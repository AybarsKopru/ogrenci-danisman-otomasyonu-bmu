using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentAdvisory.Api.Http;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Advisors;
using StudentAdvisory.Application.Students;

namespace StudentAdvisory.Api.Controllers;

/// <summary>
/// Giriş yapmış kullanıcının kendi kaydı. Kimlik her zaman token'dan alınır: URL'de başka birinin
/// kimliğini göndererek başkasının bilgisine erişmek mümkün değildir.
/// </summary>
[ApiController]
[Route("api/v1/me")]
public sealed class MeController(MyStudentService myStudent, AdvisorService advisors) : ControllerBase
{
    /// <summary>Öğrencinin kendi kaydı (kayıt durumu, danışmanı dahil).</summary>
    [HttpGet("student")]
    [Authorize(Policy = Policies.StudentOnly)]
    [ProducesResponseType<StudentDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentDetailDto>> GetMyStudent(CancellationToken cancellationToken) =>
        this.ToActionResult(await myStudent.GetAsync(cancellationToken));

    /// <summary>İletişim, adres ve veli bilgilerini günceller (her zaman serbest).</summary>
    [HttpPut("student/contact")]
    [Authorize(Policy = Policies.StudentOnly)]
    [ProducesResponseType<StudentDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StudentDetailDto>> UpdateMyContact(UpdateMyContactRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await myStudent.UpdateContactAsync(request, cancellationToken));

    /// <summary>Kimlik ve okul bilgilerini günceller. Kayıt onaylandıktan sonra 403 döner.</summary>
    [HttpPut("student/registration")]
    [Authorize(Policy = Policies.StudentOnly)]
    [ProducesResponseType<StudentDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<StudentDetailDto>> UpdateMyRegistration(UpdateMyRegistrationRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await myStudent.UpdateRegistrationAsync(request, cancellationToken));

    /// <summary>Reddedilen kaydı düzeltip tekrar onaya gönderir.</summary>
    [HttpPost("student/resubmit")]
    [Authorize(Policy = Policies.StudentOnly)]
    [ProducesResponseType<StudentDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentDetailDto>> Resubmit(ResubmitRegistrationRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await myStudent.ResubmitAsync(request, cancellationToken));

    /// <summary>Öğrencinin danışmanının iletişim bilgileri ve görüşme saatleri.</summary>
    [HttpGet("student/advisor")]
    [Authorize(Policy = Policies.StudentOnly)]
    [ProducesResponseType<AdvisorContactDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdvisorContactDto>> GetMyAdvisor(CancellationToken cancellationToken) =>
        this.ToActionResult(await myStudent.GetAdvisorAsync(cancellationToken));

    /// <summary>Danışmanın kendi profili.</summary>
    [HttpGet("advisor")]
    [Authorize(Policy = Policies.AdvisorOnly)]
    [ProducesResponseType<AdvisorDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdvisorDetailDto>> GetMyAdvisorProfile(CancellationToken cancellationToken) =>
        this.ToActionResult(await advisors.GetMineAsync(cancellationToken));

    /// <summary>Danışmanın ofis telefonu, ofis yeri ve görüşme saatlerini güncellemesi.</summary>
    [HttpPut("advisor")]
    [Authorize(Policy = Policies.AdvisorOnly)]
    [ProducesResponseType<AdvisorDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdvisorDetailDto>> UpdateMyAdvisorProfile(UpdateMyAdvisorProfileRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await advisors.UpdateMineAsync(request, cancellationToken));
}
