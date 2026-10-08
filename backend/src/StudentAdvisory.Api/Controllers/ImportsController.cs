using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentAdvisory.Api.Http;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.SchoolRegistry;

namespace StudentAdvisory.Api.Controllers;

/// <summary>
/// Okulun öğrenci bilgi sisteminden öğrenci aktarımı (Admin ve Okul Yetkilisi).
/// Akış: başlat (202) → durum "Ready" olana kadar izle → satırları incele → onayla (202) → durum "Completed".
/// </summary>
[ApiController]
[Route("api/v1/imports")]
[Authorize(Policy = Policies.ManageStudents)]
public sealed class ImportsController(StudentImportService imports) : ControllerBase
{
    /// <summary>Okul sisteminden verileri çekip önizleme hazırlanmasını başlatır (arka planda).</summary>
    [HttpPost("school-registry")]
    [ProducesResponseType<ImportDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ImportDto>> Start(CancellationToken cancellationToken)
    {
        var result = await imports.RequestAsync(cancellationToken);
        return result.IsSuccess
            ? AcceptedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value)
            : this.Failure(result.Error!);
    }

    /// <summary>Geçmiş aktarımlar (en yeni üstte).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<ImportDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ImportDto>>> List([FromQuery] ImportListQuery query, CancellationToken cancellationToken) =>
        Ok(await imports.ListAsync(query, cancellationToken));

    /// <summary>Aktarımın durumu ve özet sayıları (yeni / güncellenecek / hatalı...).</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ImportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ImportDto>> Get(Guid id, CancellationToken cancellationToken) =>
        this.ToActionResult(await imports.GetAsync(id, cancellationToken));

    /// <summary>Önizleme satırları; işleme (action) veya sonuca (outcome) göre filtrelenebilir.</summary>
    [HttpGet("{id:guid}/rows")]
    [ProducesResponseType<PagedResult<ImportRowDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ImportRowDto>>> Rows(Guid id, [FromQuery] ImportRowQuery query, CancellationToken cancellationToken) =>
        this.ToActionResult(await imports.GetRowsAsync(id, query, cancellationToken));

    /// <summary>Önizlemeyi onaylar; satırlar arka planda uygulanır. Uygulama anında her satır yeniden kontrol edilir.</summary>
    [HttpPost("{id:guid}/commit")]
    [ProducesResponseType<ImportDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ImportDto>> Commit(Guid id, CommitImportRequest request, CancellationToken cancellationToken)
    {
        var result = await imports.CommitAsync(id, request, cancellationToken);
        return result.IsSuccess
            ? AcceptedAtAction(nameof(Get), new { id }, result.Value)
            : this.Failure(result.Error!);
    }

    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<ImportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ImportDto>> Cancel(Guid id, CancelImportRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await imports.CancelAsync(id, request, cancellationToken));
}
