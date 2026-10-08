using FluentValidation;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.SchoolRegistry;

public sealed class ImportOptions
{
    public const string SectionName = "Imports";

    /// <summary>Önizleme hazır olduktan sonra onay için tanınan süre; sonra okul verisi yeniden çekilmelidir.</summary>
    public int ReviewWindowMinutes { get; set; } = 60;

    /// <summary>Tek aktarımda en fazla kaç kayıt işlenir.</summary>
    public int MaxRows { get; set; } = 20000;

    /// <summary>Arka plan işleyicisi (testlerde kapatılır, işler elle tetiklenir).</summary>
    public bool WorkerEnabled { get; set; } = true;

    public int WorkerPollIntervalSeconds { get; set; } = 3;
}

public sealed record ImportListQuery : IPagedQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed record ImportRowQuery : IPagedQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 50;
    public ImportRowAction? Action { get; init; }
    public ImportRowOutcome? Outcome { get; init; }
}

public sealed record CommitImportRequest(uint Version);

public sealed record CancelImportRequest(uint Version);

public sealed record ImportCountsDto(
    int Total,
    int Create,
    int Update,
    int Unchanged,
    int PendingRegistration,
    int Conflict,
    int Invalid,
    int Ignored,
    int Applied,
    int Failed);

public sealed record ImportDto(
    Guid Id,
    string Source,
    ImportStatus Status,
    string RequestedBy,
    DateTimeOffset RequestedAt,
    DateTimeOffset? ReadyAt,
    DateTimeOffset? ExpiresAt,
    string? CommitRequestedBy,
    DateTimeOffset? CommitRequestedAt,
    DateTimeOffset? CompletedAt,
    string? FailureReason,
    int TotalRows,
    int ProcessedRows,
    ImportCountsDto Counts,
    uint Version);

public sealed record ImportRowDto(
    int RowNumber,
    string StudentNumber,
    string FullName,
    ImportRowAction Action,
    ImportRowOutcome Outcome,
    IReadOnlyList<string> Messages,
    Guid? StudentId);

/// <summary>Öğrencinin kendi yaptığı kaydı okul sistemindeki kayıtla karşılaştırma (onay öncesi kontrol).</summary>
public sealed record RegistryMatchDto(bool Found, bool AllMatch, string Source, string? Message, IReadOnlyList<RegistryFieldComparison> Fields);

public sealed record RegistryFieldComparison(string Field, string Label, string? StudentValue, string? RegistryValue, bool Matches);

public sealed class ImportListQueryValidator : AbstractValidator<ImportListQuery>
{
    public ImportListQueryValidator() => this.AddPagingRules();
}

public sealed class ImportRowQueryValidator : AbstractValidator<ImportRowQuery>
{
    public ImportRowQueryValidator()
    {
        this.AddPagingRules();
        RuleFor(x => x.Action).IsInEnum().WithName("İşlem");
        RuleFor(x => x.Outcome).IsInEnum().WithName("Sonuç");
    }
}

public static class ImportErrors
{
    public static readonly Error NotFound = Error.NotFound("import.not_found", "Aktarım bulunamadı.");

    public static readonly Error InProgress = Error.Conflict(
        "import.in_progress",
        "Devam eden bir aktarım var. Bitmesini bekleyin veya iptal edin.");

    public static readonly Error NotReady = Error.Conflict("import.not_ready", "Aktarımın önizlemesi henüz hazır değil veya zaten uygulandı.");

    public static readonly Error Expired = Error.Conflict(
        "import.expired",
        "Önizlemenin süresi doldu; okul verisi bu arada değişmiş olabilir. Lütfen verileri yeniden çekin.");

    public static readonly Error NotCancellable = Error.Conflict("import.not_cancellable", "Yalnızca bekleyen veya önizlemesi hazır aktarımlar iptal edilebilir.");

    public static readonly Error VersionConflict = Error.Conflict(
        "concurrency.conflict",
        "Aktarım bu arada değişti. Lütfen sayfayı yenileyip tekrar deneyin.");

    public static Error RegistryUnavailable(string message) => Error.Unavailable("registry.unavailable", message);
}
