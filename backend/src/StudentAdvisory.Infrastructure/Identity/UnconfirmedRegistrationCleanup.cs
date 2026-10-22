using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Registration;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Persistence;

namespace StudentAdvisory.Infrastructure.Identity;

/// <summary>
/// E-postası süresi içinde doğrulanmayan öğrenci kayıtlarını (öğrenci kaydı, veliler ve hesap) siler.
/// Yalnızca öğrencinin kendi açtığı kayıtlar silinir (şifresi olan hesap): personel davetleri ve Öğrenci İşleri'nin /
/// okul aktarımının açtığı hesaplar şifresizdir ve bu kurala girmez. Onaylanmış veya danışman atanmış kayıt hiç silinmez.
/// Silme işlemi otomatik değişiklik loguna düşer; ayrıca nedeni belli olsun diye bir güvenlik olayı yazılır.
/// </summary>
public sealed partial class UnconfirmedRegistrationCleaner(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    IAuditLog auditLog,
    IOptions<RegistrationOptions> options,
    TimeProvider timeProvider,
    ILogger<UnconfirmedRegistrationCleaner> logger)
{
    private const int BatchSize = 100;

    /// <summary>Süresi dolmuş doğrulanmamış kayıtları siler; silinen kayıt sayısını döner.</summary>
    public async Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var retentionDays = options.Value.UnconfirmedRetentionDays;
        var cutoff = timeProvider.GetUtcNow().AddDays(-retentionDays);

        var expired = await (
                from student in db.Students.IgnoreQueryFilters() // çöp kutusundakiler de: doğrulanmamış kayıt süresiz kalmasın
                join user in db.Users on student.UserId equals user.Id
                where !user.EmailConfirmed
                    && user.PasswordHash != null
                    && user.CreatedAt < cutoff
                    && student.RegistrationStatus != RegistrationStatus.Approved
                    && !db.AdvisorAssignments.Any(a => a.StudentId == student.Id)
                    && !db.AdvisorNotes.Any(n => n.StudentId == student.Id)
                orderby user.CreatedAt
                select new { StudentId = student.Id, UserId = user.Id })
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        var deleted = 0;
        foreach (var registration in expired)
        {
            // Her kayıt ayrı işlemde silinir: biri hata verirse diğerleri etkilenmez
            try
            {
                var student = await db.Students.IgnoreQueryFilters().Include(s => s.Guardians).SingleAsync(s => s.Id == registration.StudentId, cancellationToken);
                var user = await userManager.FindByIdAsync(registration.UserId.ToString());
                if (user is null)
                {
                    continue;
                }

                db.Students.Remove(student);
                auditLog.Record(new AuditEvent(
                    AuditCategory.Security,
                    AuditActions.UnconfirmedRegistrationDeleted,
                    "Students",
                    student.Id.ToString(),
                    student.Id,
                    new { userId = registration.UserId, retentionDays }));

                // İşlemi yapan kişi yok (sistem); silinen hesap ayrıntıda yazılır.
                // UserManager aynı veritabanı bağlamını kullanır: öğrenci, veliler, hesap ve log tek işlemde kaydedilir
                var result = await userManager.DeleteAsync(user);
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
                }

                deleted++;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                LogDeleteFailed(logger, ex, registration.StudentId);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }

        if (deleted > 0)
        {
            LogDeleted(logger, deleted, retentionDays);
        }

        return deleted;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "E-postası {Days} gün içinde doğrulanmayan {Count} öğrenci kaydı silindi")]
    private static partial void LogDeleted(ILogger logger, int count, int days);

    [LoggerMessage(Level = LogLevel.Error, Message = "Doğrulanmamış öğrenci kaydı {StudentId} silinemedi")]
    private static partial void LogDeleteFailed(ILogger logger, Exception exception, Guid studentId);
}

/// <summary>Doğrulanmamış kayıt temizliğini açılışta ve sonra belirli aralıklarla çalıştırır.</summary>
public sealed partial class UnconfirmedRegistrationCleanupWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<RegistrationOptions> options,
    TimeProvider timeProvider,
    ILogger<UnconfirmedRegistrationCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.CleanupWorkerEnabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.CleanupIntervalMinutes), timeProvider);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<UnconfirmedRegistrationCleaner>().DeleteExpiredAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                LogCleanupFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Doğrulanmamış kayıt temizliği sırasında hata oluştu")]
    private static partial void LogCleanupFailed(ILogger logger, Exception exception);
}
