using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.SchoolRegistry;

/// <summary>
/// Aktarımların arka plan işleri: önizleme hazırlama (okul sisteminden çek + sınıflandır) ve onaylanan
/// aktarımı satır satır uygulama. Her satır ayrı bir veritabanı işleminde uygulanır; bir satırdaki hata
/// diğerlerini etkilemez. İşleyici yeniden başlasa da kaldığı satırdan devam eder.
/// </summary>
public sealed partial class StudentImportProcessor(
    IAppDbContext db,
    ISchoolRegistryClient registry,
    StudentImportPlanner planner,
    IServiceScopeFactory scopeFactory,
    IAuditContext auditContext,
    IOptions<ImportOptions> options,
    TimeProvider timeProvider,
    ILogger<StudentImportProcessor> logger)
{
    private const int CommitBatchSize = 50;

    internal static readonly JsonSerializerOptions PayloadJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Sıradaki işi yapar. İş yoksa false döner.</summary>
    public async Task<bool> ProcessNextAsync(CancellationToken cancellationToken)
    {
        await ExpireStaleAsync(cancellationToken);

        var job = await db.StudentImports
            .Where(i => i.Status == ImportStatus.Pending || i.Status == ImportStatus.Committing)
            .OrderBy(i => i.RequestedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (job is null)
        {
            return false;
        }

        // Arka plandaki değişiklikler, aktarımı isteyen / onaylayan kişi adına log'a yazılır
        auditContext.ActAs(job.CommitRequestedByUserId ?? job.RequestedByUserId);

        if (job.Status == ImportStatus.Pending)
        {
            await BuildPreviewAsync(job, cancellationToken);
        }
        else
        {
            await CommitAsync(job, cancellationToken);
        }

        return true;
    }

    private async Task BuildPreviewAsync(StudentImport job, CancellationToken cancellationToken)
    {
        LogPreviewStarted(logger, job.Id);
        var rows = new List<StudentImportRow>();
        try
        {
            var reference = await planner.LoadReferenceDataAsync(cancellationToken);
            var seenNumbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenNationalIds = new HashSet<string>(StringComparer.Ordinal);
            var maxRows = options.Value.MaxRows;

            await foreach (var record in registry.GetStudentsAsync(cancellationToken))
            {
                if (rows.Count >= maxRows)
                {
                    throw new SchoolRegistryException($"Okul sisteminden {maxRows} kayıttan fazlası geldi; aktarım sınırı aşıldı.");
                }

                var plan = seenNumbers.Add(record.StudentNumber ?? string.Empty) & seenNationalIds.Add(record.NationalId ?? string.Empty)
                    ? await planner.PlanAsync(record, reference, cancellationToken)
                    : new ImportPlan(ImportRowAction.Invalid, ["Aynı öğrenci numarası veya TC kimlik numarası okul listesinde birden fazla kez geçiyor."], null, null);

                rows.Add(new StudentImportRow(
                    job.Id,
                    rows.Count + 1,
                    record.StudentNumber ?? string.Empty,
                    $"{record.FirstName} {record.LastName}".Trim(),
                    plan.Action,
                    plan.Messages,
                    JsonSerializer.Serialize(record, PayloadJson),
                    plan.StudentId));
            }
        }
        catch (SchoolRegistryException ex)
        {
            LogPreviewFailed(logger, ex, job.Id);
            job.MarkFailed(ex.Message, timeProvider.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        db.StudentImportRows.AddRange(rows);
        job.MarkReady(rows.Count, timeProvider.GetUtcNow(), TimeSpan.FromMinutes(options.Value.ReviewWindowMinutes));
        await db.SaveChangesAsync(cancellationToken);
        LogPreviewReady(logger, job.Id, rows.Count);
    }

    private async Task CommitAsync(StudentImport job, CancellationToken cancellationToken)
    {
        LogCommitStarted(logger, job.Id);
        var committedBy = job.CommitRequestedByUserId ?? job.RequestedByUserId;
        var reference = await planner.LoadReferenceDataAsync(cancellationToken);

        while (true)
        {
            var batch = await db.StudentImportRows
                .Where(r => r.ImportId == job.Id && r.Outcome == ImportRowOutcome.NotApplied)
                .OrderBy(r => r.RowNumber)
                .Take(CommitBatchSize)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0)
            {
                break;
            }

            foreach (var row in batch)
            {
                await ApplyRowAsync(row, reference, committedBy, cancellationToken);
                job.RecordProcessedRow();
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        job.MarkCompleted(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await ClearPayloadsAsync(job.Id, cancellationToken);
        LogCommitCompleted(logger, job.Id);
    }

    private async Task ApplyRowAsync(StudentImportRow row, ImportReferenceData reference, Guid committedBy, CancellationToken cancellationToken)
    {
        var record = row.Payload is null ? null : JsonSerializer.Deserialize<RegistryStudent>(row.Payload, PayloadJson);
        if (record is null)
        {
            row.MarkSkipped();
            return;
        }

        try
        {
            // Her satır kendi kapsamında (ayrı veritabanı bağlamı ve işlem) uygulanır: hata diğer satırları etkilemez
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<IAuditContext>().ActAs(committedBy);
            var applier = scope.ServiceProvider.GetRequiredService<StudentImportRowApplier>();
            var result = await applier.ApplyAsync(record, reference, committedBy, cancellationToken);

            row.Classify(result.Plan.Action, result.Plan.Messages, result.StudentId ?? result.Plan.StudentId);
            switch (result.Outcome)
            {
                case ImportRowOutcome.Applied:
                    row.MarkApplied(result.StudentId!.Value);
                    break;
                case ImportRowOutcome.Failed:
                    row.MarkFailed(result.Error ?? "Satır uygulanamadı.");
                    break;
                default:
                    row.MarkSkipped();
                    break;
            }
        }
        catch (DbUpdateException ex)
        {
            LogRowFailed(logger, ex, row.ImportId, row.RowNumber);
            row.MarkFailed("Satır veritabanına kaydedilemedi (aynı anda yapılan başka bir işlemle çakışma veya veri hatası). Ayrıntılar sistem loglarında; aktarımı yeniden çalıştırabilirsiniz.");
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            LogRowFailed(logger, ex, row.ImportId, row.RowNumber);
            row.MarkFailed("Satır uygulanırken beklenmeyen bir hata oluştu.");
        }
    }

    /// <summary>Onay süresi geçmiş önizlemeleri kapatır ve ham verilerini siler.</summary>
    private async Task ExpireStaleAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var stale = await db.StudentImports
            .Where(i => i.Status == ImportStatus.Ready && i.ExpiresAt <= now)
            .ToListAsync(cancellationToken);
        foreach (var job in stale)
        {
            job.Expire(now);
            await db.SaveChangesAsync(cancellationToken);
            await ClearPayloadsAsync(job.Id, cancellationToken);
        }
    }

    // KVKK: okuldan gelen ham veriler (TC dahil) aktarım bittikten sonra saklanmaz
    internal Task<int> ClearPayloadsAsync(Guid importId, CancellationToken cancellationToken) =>
        db.StudentImportRows
            .Where(r => r.ImportId == importId && r.Payload != null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Payload, (string?)null), cancellationToken);

    [LoggerMessage(Level = LogLevel.Information, Message = "Aktarım {ImportId}: okul sisteminden veriler çekiliyor")]
    private static partial void LogPreviewStarted(ILogger logger, Guid importId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Aktarım {ImportId}: önizleme hazır ({RowCount} kayıt)")]
    private static partial void LogPreviewReady(ILogger logger, Guid importId, int rowCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Aktarım {ImportId}: okul sisteminden veri alınamadı")]
    private static partial void LogPreviewFailed(ILogger logger, Exception exception, Guid importId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Aktarım {ImportId}: uygulanıyor")]
    private static partial void LogCommitStarted(ILogger logger, Guid importId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Aktarım {ImportId}: tamamlandı")]
    private static partial void LogCommitCompleted(ILogger logger, Guid importId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Aktarım {ImportId}: {RowNumber}. satır uygulanamadı")]
    private static partial void LogRowFailed(ILogger logger, Exception exception, Guid importId, int rowNumber);
}

public sealed record RowApplyResult(ImportPlan Plan, ImportRowOutcome Outcome, Guid? StudentId, string? Error);

/// <summary>Tek bir aktarım satırını uygular (her satır için ayrı kapsamda oluşturulur).</summary>
public sealed class StudentImportRowApplier(
    IAppDbContext db,
    StudentImportPlanner planner,
    IIdentityService identity,
    IAccountNotifier notifier,
    TimeProvider timeProvider)
{
    public async Task<RowApplyResult> ApplyAsync(RegistryStudent record, ImportReferenceData reference, Guid committedByUserId, CancellationToken cancellationToken)
    {
        // Önizlemeden bu yana sistem değişmiş olabilir: karar yeniden verilir
        var plan = await planner.PlanAsync(record, reference, cancellationToken);
        return plan.Action switch
        {
            ImportRowAction.Create => await CreateAsync(plan, committedByUserId, cancellationToken),
            ImportRowAction.Update => await UpdateAsync(plan, cancellationToken),
            ImportRowAction.Unchanged => await MarkSyncedAsync(plan, cancellationToken),
            _ => new RowApplyResult(plan, ImportRowOutcome.Skipped, plan.StudentId, null),
        };
    }

    private async Task<RowApplyResult> CreateAsync(ImportPlan plan, Guid committedByUserId, CancellationToken cancellationToken)
    {
        var planned = plan.Student!;
        var now = timeProvider.GetUtcNow();

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var account = await identity.CreateUserAsync(
            new NewUserAccount(planned.Email, $"{planned.Personal.FirstName} {planned.Personal.LastName}", Roles.Student, Password: null, EmailConfirmed: false),
            cancellationToken);
        if (!account.IsSuccess)
        {
            return new RowApplyResult(plan, ImportRowOutcome.Failed, null, account.Error!.Message);
        }

        var student = Student.CreateApproved(
            account.Value, planned.Email, planned.Personal, planned.School, planned.Contact, planned.Guardians, committedByUserId, now);
        if (planned.Status != AcademicStatus.Active)
        {
            student.ChangeAcademicStatus(planned.Status);
        }

        student.MarkSyncedFromRegistry(now);
        db.Students.Add(student);

        // Öğrenci şifresini davet e-postasındaki bağlantıyla belirler
        await notifier.QueueInvitationAsync(account.Value, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new RowApplyResult(plan, ImportRowOutcome.Applied, student.Id, null);
    }

    private async Task<RowApplyResult> UpdateAsync(ImportPlan plan, CancellationToken cancellationToken)
    {
        var planned = plan.Student!;
        var now = timeProvider.GetUtcNow();
        var student = await db.Students.SingleAsync(s => s.Id == plan.StudentId, cancellationToken);

        student.UpdatePersonalInfo(planned.Personal);
        student.UpdateSchoolInfo(planned.School);
        if (student.AcademicStatus != planned.Status)
        {
            student.ChangeAcademicStatus(planned.Status);
            if (planned.Status is AcademicStatus.Graduated or AcademicStatus.Withdrawn)
            {
                var active = await db.AdvisorAssignments.SingleOrDefaultAsync(a => a.StudentId == student.Id && a.EndedAt == null, cancellationToken);
                active?.End(now);
            }
        }

        student.MarkSyncedFromRegistry(now);
        await identity.SetFullNameAsync(student.UserId, student.FullName, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new RowApplyResult(plan, ImportRowOutcome.Applied, student.Id, null);
    }

    private async Task<RowApplyResult> MarkSyncedAsync(ImportPlan plan, CancellationToken cancellationToken)
    {
        var student = await db.Students.SingleAsync(s => s.Id == plan.StudentId, cancellationToken);
        student.MarkSyncedFromRegistry(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return new RowApplyResult(plan, ImportRowOutcome.Skipped, student.Id, null);
    }
}
