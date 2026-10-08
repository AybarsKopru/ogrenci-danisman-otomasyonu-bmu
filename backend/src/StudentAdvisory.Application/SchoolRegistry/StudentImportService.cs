using System.Globalization;
using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.SchoolRegistry;

/// <summary>
/// Okul öğrenci bilgi sisteminden aktarım (Admin ve Okul Yetkilisi). Uzun süren işler (verileri çekme, uygulama)
/// arka planda yapılır; bu servis işi başlatır, durumunu ve önizlemesini gösterir, onaylatır veya iptal ettirir.
/// </summary>
public sealed class StudentImportService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IIdentityService identity,
    ISchoolRegistryClient registry,
    IAuditLog auditLog,
    TimeProvider timeProvider)
{
    public const string RegistrySource = "SchoolRegistry";

    public async Task<Result<ImportDto>> RequestAsync(CancellationToken cancellationToken)
    {
        if (await db.StudentImports.AnyAsync(i => i.Status == ImportStatus.Pending || i.Status == ImportStatus.Committing, cancellationToken))
        {
            return ImportErrors.InProgress;
        }

        var job = new StudentImport(RegistrySource, currentUser.RequiredUserId, timeProvider.GetUtcNow());
        db.StudentImports.Add(job);
        await db.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(job, cancellationToken);
    }

    public async Task<PagedResult<ImportDto>> ListAsync(ImportListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var page = await db.StudentImports.AsNoTracking()
            .OrderByDescending(i => i.RequestedAt)
            .ToPagedResultAsync(query, cancellationToken);

        var dtos = new List<ImportDto>(page.Items.Count);
        foreach (var job in page.Items)
        {
            dtos.Add(await ToDtoAsync(job, cancellationToken));
        }

        return new PagedResult<ImportDto>(dtos, page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<Result<ImportDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var job = await db.StudentImports.AsNoTracking().SingleOrDefaultAsync(i => i.Id == id, cancellationToken);
        return job is null ? ImportErrors.NotFound : await ToDtoAsync(job, cancellationToken);
    }

    public async Task<Result<PagedResult<ImportRowDto>>> GetRowsAsync(Guid id, ImportRowQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!await db.StudentImports.AnyAsync(i => i.Id == id, cancellationToken))
        {
            return ImportErrors.NotFound;
        }

        var rows = db.StudentImportRows.AsNoTracking().Where(r => r.ImportId == id);
        if (query.Action is { } action)
        {
            rows = rows.Where(r => r.Action == action);
        }

        if (query.Outcome is { } outcome)
        {
            rows = rows.Where(r => r.Outcome == outcome);
        }

        var page = await rows.OrderBy(r => r.RowNumber).ToPagedResultAsync(query, cancellationToken);
        return page.Map(r => new ImportRowDto(r.RowNumber, r.StudentNumber, r.FullName, r.Action, r.Outcome, r.Messages, r.StudentId));
    }

    /// <summary>Önizlemeyi onaylar; satırlar arka planda uygulanır.</summary>
    public async Task<Result<ImportDto>> CommitAsync(Guid id, CommitImportRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var job = await db.StudentImports.SingleOrDefaultAsync(i => i.Id == id, cancellationToken);
        if (job is null)
        {
            return ImportErrors.NotFound;
        }

        if (job.Version != request.Version)
        {
            return ImportErrors.VersionConflict;
        }

        var now = timeProvider.GetUtcNow();
        if (job.Status != ImportStatus.Ready)
        {
            return job.Status == ImportStatus.Expired ? ImportErrors.Expired : ImportErrors.NotReady;
        }

        if (job.IsExpired(now))
        {
            return ImportErrors.Expired;
        }

        if (await db.StudentImports.AnyAsync(i => i.Status == ImportStatus.Committing, cancellationToken))
        {
            return ImportErrors.InProgress;
        }

        job.RequestCommit(currentUser.RequiredUserId, now);
        await db.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(job, cancellationToken);
    }

    public async Task<Result<ImportDto>> CancelAsync(Guid id, CancelImportRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var job = await db.StudentImports.SingleOrDefaultAsync(i => i.Id == id, cancellationToken);
        if (job is null)
        {
            return ImportErrors.NotFound;
        }

        if (job.Version != request.Version)
        {
            return ImportErrors.VersionConflict;
        }

        if (job.Status is not (ImportStatus.Pending or ImportStatus.Ready))
        {
            return ImportErrors.NotCancellable;
        }

        job.Cancel(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await db.StudentImportRows
            .Where(r => r.ImportId == id && r.Payload != null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Payload, (string?)null), cancellationToken);
        return await ToDtoAsync(job, cancellationToken);
    }

    /// <summary>
    /// Öğrencinin kayıt bilgilerini okul sistemindeki kayıtla karşılaştırır. Öğrenci İşleri, öğrencinin kendi
    /// yaptığı kaydı onaylamadan önce bilgilerin doğruluğunu buradan kontrol eder.
    /// </summary>
    public async Task<Result<RegistryMatchDto>> MatchStudentAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var student = await db.Students.AsNoTracking().Include(s => s.Department).SingleOrDefaultAsync(s => s.Id == studentId, cancellationToken);
        if (student is null)
        {
            return Students.StudentErrors.NotFound;
        }

        RegistryStudent? record;
        try
        {
            record = await registry.FindByStudentNumberAsync(student.StudentNumber, cancellationToken);
        }
        catch (SchoolRegistryException ex)
        {
            return ImportErrors.RegistryUnavailable(ex.Message);
        }

        await auditLog.WriteAsync(
            new AuditEvent(AuditCategory.DataAccess, AuditActions.RegistryRecordViewed, "Students", studentId.ToString(), studentId, new { found = record is not null }),
            cancellationToken);

        if (record is null)
        {
            return new RegistryMatchDto(
                false, false, registry.DisplayName, $"Okul sisteminde {student.StudentNumber} numaralı öğrenci bulunamadı.", []);
        }

        var turkish = CultureInfo.GetCultureInfo("tr-TR");
        var fields = new List<RegistryFieldComparison>
        {
            Field("studentNumber", "Öğrenci no", student.StudentNumber, record.StudentNumber),
            Field("nationalId", "TC kimlik no", student.NationalId, record.NationalId?.Trim()),
            Field("firstName", "Ad", student.FirstName, record.FirstName?.Trim(), ignoreCase: true),
            Field("lastName", "Soyad", student.LastName, record.LastName?.Trim(), ignoreCase: true),
            Field("birthDate", "Doğum tarihi", student.BirthDate.ToString("dd.MM.yyyy", turkish), record.BirthDate.ToString("dd.MM.yyyy", turkish)),
            Field("department", "Bölüm kodu", student.Department?.Code, record.DepartmentCode?.Trim().ToUpperInvariant()),
            Field("classYear", "Sınıf", student.ClassYear.ToString(turkish), record.ClassYear.ToString(turkish)),
        };

        return new RegistryMatchDto(true, fields.TrueForAll(f => f.Matches), registry.DisplayName, null, fields);

        static RegistryFieldComparison Field(string field, string label, string? studentValue, string? registryValue, bool ignoreCase = false) =>
            new(
                field,
                label,
                studentValue,
                registryValue,
                string.Equals(studentValue, registryValue, ignoreCase ? StringComparison.CurrentCultureIgnoreCase : StringComparison.Ordinal));
    }

    private async Task<ImportDto> ToDtoAsync(StudentImport job, CancellationToken cancellationToken)
    {
        var groups = await db.StudentImportRows.AsNoTracking()
            .Where(r => r.ImportId == job.Id)
            .GroupBy(r => new { r.Action, r.Outcome })
            .Select(g => new { g.Key.Action, g.Key.Outcome, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int ByAction(ImportRowAction action) => groups.Where(g => g.Action == action).Sum(g => g.Count);
        int ByOutcome(ImportRowOutcome outcome) => groups.Where(g => g.Outcome == outcome).Sum(g => g.Count);

        var userIds = new[] { job.RequestedByUserId, job.CommitRequestedByUserId ?? Guid.Empty }.Where(id => id != Guid.Empty).Distinct().ToList();
        var users = await identity.FindManyAsync(userIds, cancellationToken);
        string? NameOf(Guid? id) => id is { } value && users.TryGetValue(value, out var user) ? user.FullName : null;

        return new ImportDto(
            job.Id,
            registry.DisplayName,
            job.Status,
            NameOf(job.RequestedByUserId) ?? "Bilinmeyen kullanıcı",
            job.RequestedAt,
            job.ReadyAt,
            job.ExpiresAt,
            NameOf(job.CommitRequestedByUserId),
            job.CommitRequestedAt,
            job.CompletedAt,
            job.FailureReason,
            job.TotalRows,
            job.ProcessedRows,
            new ImportCountsDto(
                groups.Sum(g => g.Count),
                ByAction(ImportRowAction.Create),
                ByAction(ImportRowAction.Update),
                ByAction(ImportRowAction.Unchanged),
                ByAction(ImportRowAction.PendingRegistration),
                ByAction(ImportRowAction.Conflict),
                ByAction(ImportRowAction.Invalid),
                ByAction(ImportRowAction.Ignored),
                ByOutcome(ImportRowOutcome.Applied),
                ByOutcome(ImportRowOutcome.Failed)),
            job.Version);
    }
}
