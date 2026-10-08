using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentAdvisory.Api.Http;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Exports;
using StudentAdvisory.Application.SchoolRegistry;
using StudentAdvisory.Application.Students;

namespace StudentAdvisory.Api.Controllers;

/// <summary>
/// Öğrenci kayıtları. Okuma: Admin, Okul Yetkilisi ve danışman (yalnızca kendi öğrencileri; başkasınınkine 403).
/// Yazma: yalnızca Admin ve Okul Yetkilisi.
/// </summary>
[ApiController]
[Route("api/v1/students")]
public sealed class StudentsController(
    StudentService students,
    AssignmentService assignments,
    StudentExportService exports,
    StudentImportService imports) : ControllerBase
{
    /// <summary>Öğrenci listesi (sayfalı, aranabilir, filtrelenebilir). Danışman yalnızca kendi öğrencilerini görür.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.ViewStudents)]
    [ProducesResponseType<PagedResult<StudentListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<StudentListItemDto>>> List([FromQuery] StudentListQuery query, CancellationToken cancellationToken) =>
        this.ToActionResult(await students.ListAsync(query, cancellationToken));

    /// <summary>
    /// Öğrenci listesini Excel (xlsx) veya PDF olarak indirir; listeyle aynı filtreler kullanılır.
    /// Danışman yalnızca kendi öğrencilerini indirir. KVKK: TC kimlik no ve veli bilgileri dosyaya yazılmaz.
    /// </summary>
    [HttpGet("export")]
    [Authorize(Policy = Policies.ViewStudents)]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "application/pdf")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Export([FromQuery] StudentExportQuery query, CancellationToken cancellationToken)
    {
        var result = await exports.ExportAsync(query, cancellationToken);
        if (!result.IsSuccess)
        {
            return this.Failure(result.Error!);
        }

        var file = result.Value;
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>Öğrenci detayı. Danışmana TC kimlik no maskeli gösterilir.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.ViewStudents)]
    [ProducesResponseType<StudentDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudentDetailDto>> Get(Guid id, CancellationToken cancellationToken) =>
        this.ToActionResult(await students.GetAsync(id, cancellationToken));

    /// <summary>Öğrenci İşleri'nin öğrenci kaydı açması. Öğrenciye şifre belirleme bağlantısı gönderilir.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.ManageStudents)]
    [ProducesResponseType<StudentDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StudentDetailDto>> Create(CreateStudentRequest request, CancellationToken cancellationToken)
    {
        var result = await students.CreateAsync(request, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value)
            : this.Failure(result.Error!);
    }

    /// <summary>Tüm öğrenci bilgilerini günceller. "version" alanı son okunan değer olmalıdır (eşzamanlı düzenleme koruması).</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.ManageStudents)]
    [ProducesResponseType<StudentDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StudentDetailDto>> Update(Guid id, UpdateStudentRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await students.UpdateAsync(id, request, cancellationToken));

    /// <summary>Öğrencinin kendi yaptığı kaydı onaylar; istenirse aynı anda danışman atar.</summary>
    [HttpPost("{id:guid}/approve")]
    [Authorize(Policy = Policies.ManageStudents)]
    [ProducesResponseType<StudentDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StudentDetailDto>> Approve(Guid id, ApproveStudentRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await students.ApproveAsync(id, request, cancellationToken));

    /// <summary>Kaydı gerekçesiyle reddeder; öğrenciye e-posta gider, öğrenci düzeltip tekrar gönderebilir.</summary>
    [HttpPost("{id:guid}/reject")]
    [Authorize(Policy = Policies.ManageStudents)]
    [ProducesResponseType<StudentDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentDetailDto>> Reject(Guid id, RejectStudentRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await students.RejectAsync(id, request, cancellationToken));

    /// <summary>Akademik durum (aktif, kayıt dondurdu, mezun, ayrıldı). Mezun/ayrılan öğrencinin danışmanlığı sona erer.</summary>
    [HttpPut("{id:guid}/academic-status")]
    [Authorize(Policy = Policies.ManageStudents)]
    [ProducesResponseType<StudentDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentDetailDto>> ChangeAcademicStatus(Guid id, ChangeAcademicStatusRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await students.ChangeAcademicStatusAsync(id, request, cancellationToken));

    /// <summary>Danışman atar veya başka danışmana aktarır (aktarmada gerekçe zorunlu). Eski atama geçmişte kalır.</summary>
    [HttpPut("{id:guid}/advisor")]
    [Authorize(Policy = Policies.ManageStudents)]
    [ProducesResponseType<AdvisorRef>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdvisorRef>> AssignAdvisor(Guid id, AssignAdvisorRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await assignments.AssignAsync(id, request, cancellationToken));

    /// <summary>
    /// Öğrencinin bilgilerini okulun öğrenci bilgi sistemindeki kayıtla karşılaştırır. Öğrencinin kendi yaptığı
    /// kaydı onaylamadan önce bilgilerin doğruluğunu kontrol etmek için kullanılır.
    /// </summary>
    [HttpGet("{id:guid}/registry-match")]
    [Authorize(Policy = Policies.ManageStudents)]
    [ProducesResponseType<RegistryMatchDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<RegistryMatchDto>> RegistryMatch(Guid id, CancellationToken cancellationToken) =>
        this.ToActionResult(await imports.MatchStudentAsync(id, cancellationToken));

    /// <summary>Öğrencinin danışman atama/aktarma geçmişi (en yeni önce).</summary>
    [HttpGet("{id:guid}/advisor-history")]
    [Authorize(Policy = Policies.ManageStudents)]
    [ProducesResponseType<IReadOnlyList<AssignmentHistoryItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AssignmentHistoryItemDto>>> AdvisorHistory(Guid id, CancellationToken cancellationToken) =>
        this.ToActionResult(await assignments.GetHistoryAsync(id, cancellationToken));
}
