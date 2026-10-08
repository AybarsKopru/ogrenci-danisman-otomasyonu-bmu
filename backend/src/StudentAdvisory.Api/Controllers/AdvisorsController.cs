using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentAdvisory.Api.Http;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Advisors;
using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Api.Controllers;

/// <summary>Danışman kayıtları. Görüntüleme: Admin ve Okul Yetkilisi (atama ekranı için). Oluşturma/güncelleme: Admin.</summary>
[ApiController]
[Route("api/v1/advisors")]
public sealed class AdvisorsController(AdvisorService advisors) : ControllerBase
{
    /// <summary>Danışman listesi; her danışmanın aktif öğrenci sayısıyla birlikte.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.ManageStudents)]
    [ProducesResponseType<PagedResult<AdvisorListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AdvisorListItemDto>>> List([FromQuery] AdvisorListQuery query, CancellationToken cancellationToken) =>
        Ok(await advisors.ListAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.ManageStudents)]
    [ProducesResponseType<AdvisorDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdvisorDetailDto>> Get(Guid id, CancellationToken cancellationToken) =>
        this.ToActionResult(await advisors.GetAsync(id, cancellationToken));

    /// <summary>Danışman hesabı açar; danışmana şifre belirleme bağlantısı gönderilir.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<AdvisorDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdvisorDetailDto>> Create(CreateAdvisorRequest request, CancellationToken cancellationToken)
    {
        var result = await advisors.CreateAsync(request, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value)
            : this.Failure(result.Error!);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<AdvisorDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdvisorDetailDto>> Update(Guid id, UpdateAdvisorRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await advisors.UpdateAsync(id, request, cancellationToken));
}
