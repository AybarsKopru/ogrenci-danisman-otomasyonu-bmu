using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentAdvisory.Api.Http;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Admin;
using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Api.Controllers;

/// <summary>Admin paneli: özet istatistikler ve değiştirilemez log kayıtları (yalnızca Admin).</summary>
[ApiController]
[Route("api/v1/admin")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class AdminController(DashboardService dashboard, AuditLogService auditLogs) : ControllerBase
{
    /// <summary>
    /// Kullanıcı, öğrenci ve danışman sayıları; onay bekleyen ve danışmanı olmayan öğrenciler; danışman yükleri;
    /// son atama/aktarmalar; son aktarım; son 24 saatin güvenlik olayları.
    /// </summary>
    [HttpGet("dashboard")]
    [ProducesResponseType<DashboardDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardDto>> Dashboard(CancellationToken cancellationToken) =>
        Ok(await dashboard.GetAsync(cancellationToken));

    /// <summary>
    /// Log kayıtları (en yeni üstte). Tarih aralığı, kategori, işlem, tablo, kayıt, kullanıcı veya ilgili öğrenciye göre
    /// filtrelenebilir. Şifreli alanlar (TC, not içeriği) loglarda maskeli/gizlidir.
    /// </summary>
    [HttpGet("audit-logs")]
    [ProducesResponseType<PagedResult<AuditLogDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> AuditLogs([FromQuery] AuditLogQuery query, CancellationToken cancellationToken) =>
        Ok(await auditLogs.ListAsync(query, cancellationToken));

    /// <summary>
    /// Log kayıtlarını listeyle aynı filtrelerle Excel olarak indirir (en yeni üstte, Türkçe alan adlarıyla).
    /// Dışa aktarmanın kendisi de log'a yazılır.
    /// </summary>
    [HttpGet("audit-logs/export")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportAuditLogs([FromQuery] AuditLogQuery query, CancellationToken cancellationToken)
    {
        var result = await auditLogs.ExportAsync(query, cancellationToken);
        if (!result.IsSuccess)
        {
            return this.Failure(result.Error!);
        }

        var file = result.Value;
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpGet("audit-logs/{id:long}")]
    [ProducesResponseType<AuditLogDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AuditLogDto>> AuditLog(long id, CancellationToken cancellationToken) =>
        this.ToActionResult(await auditLogs.GetAsync(id, cancellationToken));
}
