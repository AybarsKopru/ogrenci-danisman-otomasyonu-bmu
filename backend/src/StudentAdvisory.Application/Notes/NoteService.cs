using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Notes;

/// <summary>
/// Danışman notları. Erişim kuralı her istekte veritabanından kontrol edilir: notları yalnızca öğrencinin
/// ŞU ANKİ danışmanı görür. Öğrenci aktarılınca notlar öğrenciyle birlikte yeni danışmana geçer; eski danışman
/// artık göremez. Öğrenci, Admin ve Okul Yetkilisi not içeriğini göremez.
/// </summary>
public sealed class NoteService(IAppDbContext db, ICurrentUser currentUser, IAuditLog auditLog, TimeProvider timeProvider)
{
    public async Task<Result<PagedResult<NoteDto>>> ListAsync(Guid studentId, NoteListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var advisorId = await GetCurrentAdvisorIdAsync(studentId, cancellationToken);
        if (advisorId is null)
        {
            return NoteErrors.AccessDenied;
        }

        var notes = db.AdvisorNotes.AsNoTracking().Where(n => n.StudentId == studentId && !n.IsDeleted);
        if (query.Type is { } type)
        {
            notes = notes.Where(n => n.Type == type);
        }

        // İçerik şifreli olduğu için önce varlıklar okunur (çözülür), sonra yanıta dönüştürülür
        var page = await notes
            .Include(n => n.AuthorAdvisor)
            // Önce görüşmeler (en yeni görüşme üstte), sonra tarihsiz genel notlar; aynı gün içinde en son yazılan üstte
            .OrderBy(n => n.MeetingDate == null)
            .ThenByDescending(n => n.MeetingDate)
            .ThenByDescending(n => n.CreatedAt)
            .ToPagedResultAsync(query, cancellationToken);

        // Not içeriği log'a yazılmaz; yalnızca kimin hangi öğrencinin notlarını okuduğu
        await auditLog.WriteAsync(
            new AuditEvent(AuditCategory.DataAccess, AuditActions.NotesViewed, "AdvisorNotes", studentId.ToString(), studentId, new { count = page.Items.Count }),
            cancellationToken);
        return page.Map(note => ToDto(note, advisorId.Value));
    }

    public async Task<Result<NoteDto>> CreateAsync(Guid studentId, CreateNoteRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var advisorId = await GetCurrentAdvisorIdAsync(studentId, cancellationToken);
        if (advisorId is null)
        {
            return NoteErrors.AccessDenied;
        }

        var note = new AdvisorNote(studentId, advisorId.Value, request.Type, request.MeetingDate, Text.Clean(request.Subject), request.Content);
        db.AdvisorNotes.Add(note);
        await db.SaveChangesAsync(cancellationToken);

        return await GetAsync(note.Id, advisorId.Value, cancellationToken);
    }

    public async Task<Result<NoteDto>> UpdateAsync(Guid studentId, Guid noteId, UpdateNoteRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (note, advisorId, error) = await LoadEditableAsync(studentId, noteId, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        if (note!.Version != request.Version)
        {
            return NoteErrors.VersionConflict;
        }

        note.Update(request.Type, request.MeetingDate, Text.Clean(request.Subject), request.Content);
        await db.SaveChangesAsync(cancellationToken);

        return await GetAsync(note.Id, advisorId, cancellationToken);
    }

    /// <summary>Notu "silindi" olarak işaretler (veritabanından silinmez, listelerde görünmez).</summary>
    public async Task<Result> DeleteAsync(Guid studentId, Guid noteId, uint version, CancellationToken cancellationToken)
    {
        var (note, _, error) = await LoadEditableAsync(studentId, noteId, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        if (note!.Version != version)
        {
            return NoteErrors.VersionConflict;
        }

        note.Delete(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>Kullanıcı bu öğrencinin şu anki danışmanıysa danışman kimliği, değilse null.</summary>
    private async Task<Guid?> GetCurrentAdvisorIdAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequiredUserId;
        var ids = await db.AdvisorAssignments
            .Where(a => a.StudentId == studentId && a.EndedAt == null && a.Advisor!.UserId == userId)
            .Select(a => a.AdvisorId)
            .Take(1)
            .ToListAsync(cancellationToken);
        return ids.Count == 0 ? null : ids[0];
    }

    private async Task<(AdvisorNote? Note, Guid AdvisorId, Error? Error)> LoadEditableAsync(Guid studentId, Guid noteId, CancellationToken cancellationToken)
    {
        var advisorId = await GetCurrentAdvisorIdAsync(studentId, cancellationToken);
        if (advisorId is null)
        {
            return (null, Guid.Empty, NoteErrors.AccessDenied);
        }

        var note = await db.AdvisorNotes.SingleOrDefaultAsync(n => n.Id == noteId && n.StudentId == studentId && !n.IsDeleted, cancellationToken);
        if (note is null)
        {
            return (null, advisorId.Value, NoteErrors.NotFound);
        }

        return note.AuthorAdvisorId == advisorId
            ? (note, advisorId.Value, null)
            : (null, advisorId.Value, NoteErrors.NotAuthor);
    }

    private async Task<Result<NoteDto>> GetAsync(Guid noteId, Guid currentAdvisorId, CancellationToken cancellationToken)
    {
        var note = await db.AdvisorNotes.AsNoTracking().Include(n => n.AuthorAdvisor).SingleAsync(n => n.Id == noteId, cancellationToken);
        return ToDto(note, currentAdvisorId);
    }

    private static NoteDto ToDto(AdvisorNote note, Guid currentAdvisorId) => new(
        note.Id,
        note.Type,
        note.MeetingDate,
        note.Subject,
        note.Content,
        new NoteAuthorDto(
            note.AuthorAdvisorId,
            note.AuthorAdvisor switch
            {
                null => "Bilinmeyen danışman",
                { IsDeleted: true } => "Silinmiş danışman",
                var author => author.FullName,
            }),
        note.AuthorAdvisorId == currentAdvisorId,
        note.CreatedAt,
        note.UpdatedAt,
        note.Version);
}
