using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Students;

/// <summary>
/// Öğrenci ↔ danışman ataması ve aktarması (yalnızca Admin ve Okul Yetkilisi).
/// Aktarmada eski atama silinmez, bitiş tarihiyle kapatılır: geçmiş her zaman izlenebilir.
/// </summary>
public sealed class AssignmentService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IIdentityService identity,
    IAccountNotifier notifier,
    TimeProvider timeProvider)
{
    public async Task<Result<AdvisorRef>> AssignAsync(Guid studentId, AssignAdvisorRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var student = await db.Students.SingleOrDefaultAsync(s => s.Id == studentId, cancellationToken);
        if (student is null)
        {
            return StudentErrors.NotFound;
        }

        if (!student.IsApproved || student.AcademicStatus is AcademicStatus.Graduated or AcademicStatus.Withdrawn)
        {
            return AssignmentErrors.StudentNotAssignable;
        }

        var advisorResult = await LoadAssignableAdvisorAsync(request.AdvisorId, cancellationToken);
        if (!advisorResult.IsSuccess)
        {
            return advisorResult.Error!;
        }

        var advisor = advisorResult.Value;
        var current = await db.AdvisorAssignments.SingleOrDefaultAsync(a => a.StudentId == studentId && a.EndedAt == null, cancellationToken);
        if (current?.AdvisorId == advisor.Id)
        {
            return AssignmentErrors.AlreadyAssigned;
        }

        var reason = Text.CleanOptional(request.Reason);
        if (current is not null && reason is null)
        {
            return AssignmentErrors.ReasonRequired;
        }

        // Eski atamayı kapatma ve yenisini açma tek bir işlem: ya ikisi birden olur ya hiçbiri.
        // Veritabanındaki "tek aktif atama" indeksi, aynı anda yapılan iki aktarmadan birini reddeder.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        if (current is not null)
        {
            current.End(timeProvider.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
        }

        AddAssignment(student, advisor, reason);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new AdvisorRef(advisor.Id, advisor.FullName, advisor.Email);
    }

    public async Task<Result<IReadOnlyList<AssignmentHistoryItemDto>>> GetHistoryAsync(Guid studentId, CancellationToken cancellationToken)
    {
        if (!await db.Students.AnyAsync(s => s.Id == studentId, cancellationToken))
        {
            return StudentErrors.NotFound;
        }

        var rows = await db.AdvisorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .OrderByDescending(a => a.StartedAt)
            .Select(a => new
            {
                a.Id,
                a.AdvisorId,
                a.Advisor!.Title,
                a.Advisor.FirstName,
                a.Advisor.LastName,
                a.Advisor.Email,
                AdvisorDeleted = a.Advisor.DeletedAt != null,
                a.StartedAt,
                a.EndedAt,
                a.Reason,
                a.AssignedByUserId,
            })
            .ToListAsync(cancellationToken);

        var assigners = await identity.FindManyAsync([.. rows.Select(r => r.AssignedByUserId).Distinct()], cancellationToken);

        return rows
            .Select(r => new AssignmentHistoryItemDto(
                r.Id,
                new AdvisorRef(
                    r.AdvisorId,
                    $"{r.Title.ToDisplayName()} {r.FirstName} {r.LastName}" + (r.AdvisorDeleted ? " (silindi)" : string.Empty),
                    r.Email),
                r.StartedAt,
                r.EndedAt,
                r.Reason,
                r.AssignedByUserId,
                assigners.TryGetValue(r.AssignedByUserId, out var assigner) ? assigner.FullName : "Bilinmeyen kullanıcı"))
            .ToList();
    }

    /// <summary>Danışman var mı ve hesabı aktif mi?</summary>
    internal async Task<Result<Advisor>> LoadAssignableAdvisorAsync(Guid advisorId, CancellationToken cancellationToken)
    {
        var advisor = await db.Advisors.SingleOrDefaultAsync(a => a.Id == advisorId && a.DeletedAt == null, cancellationToken);
        if (advisor is null)
        {
            return AssignmentErrors.AdvisorNotFound;
        }

        var account = await identity.FindAsync(advisor.UserId, cancellationToken);
        if (account is not { IsActive: true })
        {
            return AssignmentErrors.AdvisorInactive;
        }

        return advisor;
    }

    /// <summary>Yeni atamayı ekler ve öğrenciye bildirim kuyruğa alır. Kaydetmek çağıranın sorumluluğundadır.</summary>
    internal void AddAssignment(Student student, Advisor advisor, string? reason)
    {
        db.AdvisorAssignments.Add(new AdvisorAssignment(student.Id, advisor.Id, currentUser.RequiredUserId, timeProvider.GetUtcNow(), reason));
        notifier.QueueAdvisorAssigned(student.Email, student.FullName, advisor.FullName);
    }
}
