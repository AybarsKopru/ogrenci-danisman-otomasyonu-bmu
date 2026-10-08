using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentAdvisory.Api.Http;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Organization;
using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Api.Controllers;

/// <summary>Fakülte ve bölüm tanımları. Listeyi herkes görebilir (kayıt formu için), değişiklik yalnızca Admin.</summary>
[ApiController]
[Route("api/v1")]
public sealed class OrganizationController(OrganizationService organizationService) : ControllerBase
{
    /// <summary>Fakülteler ve bölümleri. Pasif kayıtları yalnızca Admin görebilir (includeInactive=true).</summary>
    [HttpGet("faculties")]
    [AllowAnonymous]
    [ProducesResponseType<IReadOnlyList<FacultyDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FacultyDto>>> ListFaculties([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var faculties = await organizationService.ListAsync(includeInactive && User.IsInRole(Roles.Admin), cancellationToken);
        return Ok(faculties);
    }

    [HttpPost("faculties")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<FacultyDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FacultyDto>> CreateFaculty(CreateFacultyRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await organizationService.CreateFacultyAsync(request, cancellationToken));

    [HttpPut("faculties/{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateFaculty(Guid id, UpdateFacultyRequest request, CancellationToken cancellationToken) =>
        this.ToNoContent(await organizationService.UpdateFacultyAsync(id, request, cancellationToken));

    [HttpPost("departments")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<DepartmentDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DepartmentDto>> CreateDepartment(CreateDepartmentRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await organizationService.CreateDepartmentAsync(request, cancellationToken));

    [HttpPut("departments/{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateDepartment(Guid id, UpdateDepartmentRequest request, CancellationToken cancellationToken) =>
        this.ToNoContent(await organizationService.UpdateDepartmentAsync(id, request, cancellationToken));
}
