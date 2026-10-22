using System.Text.Json;
using FluentValidation;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Admin;

public sealed record DashboardDto(
    UserStatistics Users,
    StudentStatisticsDto Students,
    AdvisorStatisticsDto Advisors,
    IReadOnlyList<DepartmentLoadDto> Departments,
    IReadOnlyList<RecentAssignmentDto> RecentAssignments,
    LastImportDto? LastImport,
    SecurityStatisticsDto Security,
    DateTimeOffset GeneratedAt);

/// <param name="PendingApproval">Öğrenci İşleri onayını bekleyen kayıtlar (yapılacak iş).</param>
/// <param name="WithoutAdvisor">Onaylı, aktif veya kayıt dondurmuş ama danışmanı olmayan öğrenciler (yapılacak iş).</param>
/// <param name="IncompleteContact">Telefonu veya veli bilgisi eksik öğrenciler.</param>
public sealed record StudentStatisticsDto(
    int Total,
    int PendingApproval,
    int Rejected,
    int Approved,
    IReadOnlyDictionary<string, int> ByAcademicStatus,
    int WithoutAdvisor,
    int IncompleteContact,
    int RegisteredLast7Days);

public sealed record AdvisorLoadDto(Guid AdvisorId, string FullName, string DepartmentName, int ActiveStudents);

public sealed record AdvisorStatisticsDto(int Total, int WithoutStudents, double AverageLoad, int MaxLoad, IReadOnlyList<AdvisorLoadDto> HighestLoads);

public sealed record DepartmentLoadDto(Guid DepartmentId, string DepartmentName, string FacultyName, int ActiveStudents, int Advisors);

/// <param name="IsTransfer">true: başka danışmandan aktarma, false: ilk atama.</param>
public sealed record RecentAssignmentDto(
    Guid StudentId,
    string StudentName,
    string StudentNumber,
    bool IsTransfer,
    string? FromAdvisor,
    string ToAdvisor,
    string? Reason,
    string AssignedBy,
    DateTimeOffset At);

public sealed record LastImportDto(Guid Id, ImportStatus Status, DateTimeOffset RequestedAt, DateTimeOffset? CompletedAt, int TotalRows);

public sealed record SecurityStatisticsDto(int FailedLoginsLast24Hours, int LockoutsLast24Hours, int SessionTheftSuspectedLast7Days);

public sealed record AuditLogQuery : IPagedQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 50;
    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }
    public AuditCategory? Category { get; init; }
    public string? Action { get; init; }
    public string? TableName { get; init; }
    public string? RecordId { get; init; }
    public Guid? UserId { get; init; }

    /// <summary>Bir öğrenciyle ilgili tüm olaylar (KVKK: "verilerime kim erişti/değiştirdi").</summary>
    public Guid? SubjectStudentId { get; init; }
}

public sealed record AuditLogDto(
    long Id,
    DateTimeOffset Timestamp,
    AuditCategory Category,
    string Action,
    string TableName,
    string RecordId,
    Guid? UserId,
    string? UserName,
    string? UserEmail,
    Guid? SubjectStudentId,
    string? IpAddress,
    string? TraceId,
    JsonElement? OldValues,
    JsonElement? NewValues,
    string? RecordLabel,
    IReadOnlyList<AuditChangeDto> Changes);

/// <summary>Log kayıtlarını Excel'e aktarma: listeyle aynı filtreler (sayfa bilgisi kullanılmaz).</summary>
public sealed record AuditLogExportDocument(
    string GeneratedBy,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<string> FilterSummary,
    IReadOnlyList<AuditLogDto> Rows);

/// <summary>Log kayıtlarının Excel dosyasını üretir (Infrastructure: ClosedXML).</summary>
public interface IAuditLogExportRenderer
{
    byte[] RenderExcel(AuditLogExportDocument document);
}

public sealed class AuditLogQueryValidator : AbstractValidator<AuditLogQuery>
{
    public AuditLogQueryValidator()
    {
        this.AddPagingRules();
        RuleFor(x => x.Category).IsInEnum().WithName("Kategori");
        RuleFor(x => x.Action).MaximumLength(50).WithName("İşlem");
        RuleFor(x => x.TableName).MaximumLength(100).WithName("Tablo");
        RuleFor(x => x.RecordId).MaximumLength(100).WithName("Kayıt");
        RuleFor(x => x.To)
            .GreaterThanOrEqualTo(x => x.From)
            .When(x => x.From is not null && x.To is not null)
            .WithMessage("Bitiş tarihi başlangıçtan önce olamaz.")
            .WithName("Bitiş");
    }
}

public static class AdminErrors
{
    public static readonly Error AuditLogNotFound = Error.NotFound("audit_log.not_found", "Log kaydı bulunamadı.");

    public static Error TooManyAuditLogs(int count, int max) => Error.Validation(
        "export.too_many_rows",
        $"Seçilen filtrelerle {count} log kaydı bulundu; tek seferde en fazla {max} kayıt dışa aktarılabilir. Lütfen tarih aralığını daraltın.");
}
