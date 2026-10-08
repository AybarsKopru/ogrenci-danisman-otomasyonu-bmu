using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentAdvisory.Api.Http;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Notes;

namespace StudentAdvisory.Api.Controllers;

/// <summary>
/// Danışman notları. Yalnızca öğrencinin ŞU ANKİ danışmanı erişebilir; Admin, Okul Yetkilisi ve öğrencinin
/// kendisi not içeriğini göremez. Öğrenci aktarılınca notlar yeni danışmana geçer.
/// </summary>
[ApiController]
[Route("api/v1/students/{studentId:guid}/notes")]
[Authorize(Policy = Policies.AdvisorOnly)]
public sealed class NotesController(NoteService notes) : ControllerBase
{
    /// <summary>Öğrencinin notları (önce görüşmeler, en yeni üstte).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<NoteDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<NoteDto>>> List(Guid studentId, [FromQuery] NoteListQuery query, CancellationToken cancellationToken) =>
        this.ToActionResult(await notes.ListAsync(studentId, query, cancellationToken));

    [HttpPost]
    [ProducesResponseType<NoteDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<NoteDto>> Create(Guid studentId, CreateNoteRequest request, CancellationToken cancellationToken)
    {
        var result = await notes.CreateAsync(studentId, request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.Failure(result.Error!);
    }

    /// <summary>Notu düzenler (yalnızca notu yazan danışman).</summary>
    [HttpPut("{noteId:guid}")]
    [ProducesResponseType<NoteDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<NoteDto>> Update(Guid studentId, Guid noteId, UpdateNoteRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await notes.UpdateAsync(studentId, noteId, request, cancellationToken));

    /// <summary>Notu siler (yalnızca notu yazan danışman). Not veritabanından silinmez, "silindi" olarak işaretlenir.</summary>
    [HttpDelete("{noteId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid studentId, Guid noteId, [FromQuery] uint version, CancellationToken cancellationToken) =>
        this.ToNoContent(await notes.DeleteAsync(studentId, noteId, version, cancellationToken));
}
