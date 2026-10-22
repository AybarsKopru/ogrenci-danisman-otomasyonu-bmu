using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Advisors;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Application.Users;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Trash;

/// <summary>
/// Öğrenci ve danışman kayıtlarını silme (yalnızca Admin). Silme kalıcı değildir: kayıt çöp kutusuna taşınır,
/// tüm ekranlardan kalkar, giriş hesabı kapanır ve oturumları anında düşer. Geri alınınca kayıt ve hesap eski hâline döner.
/// Her taşıma/geri alma, gerekçesiyle birlikte otomatik log'a yazılır.
/// </summary>
public sealed class TrashService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IIdentityService identity,
    IUserAdminService users,
    IAuditLog auditLog,
    TimeProvider timeProvider)
{
    public async Task<PagedResult<TrashItemDto>> ListAsync(TrashListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var pattern = string.IsNullOrWhiteSpace(query.Search) ? null : LikePattern.Contains(SearchText.Fold(query.Search));
        var page = query.Type == TrashItemType.Student
            ? await db.Students.IgnoreQueryFilters().AsNoTracking()
                .Where(s => s.DeletedAt != null)
                .Where(s => pattern == null || EF.Functions.Like(s.SearchText, pattern, LikePattern.EscapeCharacter))
                .OrderByDescending(s => s.DeletedAt).ThenBy(s => s.Id)
                .Select(s => new TrashRow(
                    s.Id, s.FirstName + " " + s.LastName, s.Email, s.StudentNumber + " · " + s.Department!.Name, s.DeletedAt!.Value, s.DeletedByUserId, s.DeletionReason!))
                .ToPagedResultAsync(query, cancellationToken)
            : await db.Advisors.AsNoTracking()
                .Where(a => a.DeletedAt != null)
                .Where(a => pattern == null || EF.Functions.Like(a.SearchText, pattern, LikePattern.EscapeCharacter))
                .OrderByDescending(a => a.DeletedAt).ThenBy(a => a.Id)
                .Select(a => new TrashRow(
                    a.Id, a.FirstName + " " + a.LastName, a.Email, a.Department!.Name, a.DeletedAt!.Value, a.DeletedByUserId, a.DeletionReason!))
                .ToPagedResultAsync(query, cancellationToken);

        var deleters = await identity.FindManyAsync(
            [.. page.Items.Where(r => r.DeletedByUserId is not null).Select(r => r.DeletedByUserId!.Value).Distinct()], cancellationToken);

        // Çöp kutusu kişisel veri (ad, e-posta) gösterir: kim baktı log'a yazılır
        await auditLog.WriteAsync(
            new AuditEvent(
                AuditCategory.DataAccess,
                AuditActions.TrashViewed,
                query.Type == TrashItemType.Student ? "Students" : "Advisors",
                "trash",
                Details: new { count = page.Items.Count }),
            cancellationToken);

        return page.Map(r => new TrashItemDto(
            r.Id,
            query.Type,
            r.FullName,
            r.Email,
            r.Detail,
            r.DeletedAt,
            r.DeletedByUserId,
            r.DeletedByUserId is { } by && deleters.TryGetValue(by, out var deleter) ? deleter.FullName : "Bilinmeyen kullanıcı",
            r.Reason));
    }

    /// <summary>Öğrenciyi çöp kutusuna taşır. Aktif danışman ataması kapatılır; geri alınan öğrenciye danışman yeniden atanır.</summary>
    public async Task<Result> MoveStudentAsync(Guid id, MoveToTrashRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var student = await db.Students.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (student is null)
        {
            return StudentErrors.NotFound;
        }

        if (student.Version != request.Version)
        {
            return StudentErrors.VersionConflict;
        }

        var now = timeProvider.GetUtcNow();
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var accountWasActive = await users.DisableSignInAsync(student.UserId, cancellationToken);

        var assignment = await db.AdvisorAssignments.SingleOrDefaultAsync(a => a.StudentId == id && a.EndedAt == null, cancellationToken);
        assignment?.End(now);

        student.MoveToTrash(currentUser.RequiredUserId, Text.Clean(request.Reason), accountWasActive, now);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result> RestoreStudentAsync(Guid id, CancellationToken cancellationToken)
    {
        var student = await db.Students.IgnoreQueryFilters().SingleOrDefaultAsync(s => s.Id == id && s.DeletedAt != null, cancellationToken);
        return student is null ? TrashErrors.NotFound : await RestoreAsync(student, student.UserId, cancellationToken);
    }

    /// <summary>Danışmanı çöp kutusuna taşır. Aktif öğrencisi varsa reddedilir; yazdığı notlar öğrencilerde kalır.</summary>
    public async Task<Result> MoveAdvisorAsync(Guid id, MoveToTrashRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var advisor = await db.Advisors.SingleOrDefaultAsync(a => a.Id == id && a.DeletedAt == null, cancellationToken);
        if (advisor is null)
        {
            return AdvisorErrors.NotFound;
        }

        if (advisor.Version != request.Version)
        {
            return AdvisorErrors.VersionConflict;
        }

        var activeStudents = await db.AdvisorAssignments.CountAsync(a => a.AdvisorId == id && a.EndedAt == null, cancellationToken);
        if (activeStudents > 0)
        {
            return TrashErrors.AdvisorHasStudents(activeStudents);
        }

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var accountWasActive = await users.DisableSignInAsync(advisor.UserId, cancellationToken);
        advisor.MoveToTrash(currentUser.RequiredUserId, Text.Clean(request.Reason), accountWasActive, timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result> RestoreAdvisorAsync(Guid id, CancellationToken cancellationToken)
    {
        var advisor = await db.Advisors.SingleOrDefaultAsync(a => a.Id == id && a.DeletedAt != null, cancellationToken);
        return advisor is null ? TrashErrors.NotFound : await RestoreAsync(advisor, advisor.UserId, cancellationToken);
    }

    private async Task<Result> RestoreAsync(TrashableEntity entity, Guid userId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        if (entity.Restore())
        {
            await users.EnableSignInAsync(userId, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }

    private sealed record TrashRow(Guid Id, string FullName, string Email, string Detail, DateTimeOffset DeletedAt, Guid? DeletedByUserId, string Reason);
}
