using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentAdvisory.Api.Http;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Trash;

namespace StudentAdvisory.Api.Controllers;

/// <summary>
/// Öğrenci ve danışman silme (yalnızca Admin). Silinen kayıt çöp kutusuna taşınır: ekranlardan kalkar, giriş hesabı
/// kapanır; Admin geri alabilir. Taşıma ve geri alma gerekçesiyle log'a yazılır.
/// </summary>
[ApiController]
[Route("api/v1/trash")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class TrashController(TrashService trash) : ControllerBase
{
    /// <summary>Çöp kutusundaki öğrenciler veya danışmanlar (en son silinen üstte).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<TrashItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<TrashItemDto>>> List([FromQuery] TrashListQuery query, CancellationToken cancellationToken) =>
        Ok(await trash.ListAsync(query, cancellationToken));

    /// <summary>Öğrenciyi çöp kutusuna taşır; aktif danışman ataması kapanır, hesabı kapatılır.</summary>
    [HttpPost("students/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> MoveStudent(Guid id, MoveToTrashRequest request, CancellationToken cancellationToken) =>
        this.ToNoContent(await trash.MoveStudentAsync(id, request, cancellationToken));

    [HttpPost("students/{id:guid}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RestoreStudent(Guid id, CancellationToken cancellationToken) =>
        this.ToNoContent(await trash.RestoreStudentAsync(id, cancellationToken));

    /// <summary>Danışmanı çöp kutusuna taşır. Aktif öğrencisi olan danışman silinemez (409); notları öğrencilerde kalır.</summary>
    [HttpPost("advisors/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> MoveAdvisor(Guid id, MoveToTrashRequest request, CancellationToken cancellationToken) =>
        this.ToNoContent(await trash.MoveAdvisorAsync(id, request, cancellationToken));

    [HttpPost("advisors/{id:guid}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RestoreAdvisor(Guid id, CancellationToken cancellationToken) =>
        this.ToNoContent(await trash.RestoreAdvisorAsync(id, cancellationToken));
}
