using FluentValidation;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Application.Trash;

public enum TrashItemType
{
    Student,
    Advisor,
}

/// <summary>Kaydı çöp kutusuna taşıma. Gerekçe log'a yazılır; <c>Version</c> son okunan sürümdür.</summary>
public sealed record MoveToTrashRequest(string Reason, uint Version);

public sealed record TrashListQuery : IPagedQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public TrashItemType Type { get; init; } = TrashItemType.Student;

    /// <summary>Ad, soyad, e-posta (öğrencide numara da) içinde arar.</summary>
    public string? Search { get; init; }
}

/// <param name="Detail">Öğrencide "numara · bölüm", danışmanda bölüm.</param>
public sealed record TrashItemDto(
    Guid Id,
    TrashItemType Type,
    string FullName,
    string Email,
    string Detail,
    DateTimeOffset DeletedAt,
    Guid? DeletedByUserId,
    string DeletedByName,
    string Reason);

public sealed class MoveToTrashRequestValidator : AbstractValidator<MoveToTrashRequest>
{
    public MoveToTrashRequestValidator() =>
        RuleFor(x => x.Reason).NotEmpty().Length(10, TrashableEntity.MaxDeletionReasonLength).WithName("Silme gerekçesi");
}

public sealed class TrashListQueryValidator : AbstractValidator<TrashListQuery>
{
    public TrashListQueryValidator()
    {
        this.AddPagingRules();
        RuleFor(x => x.Type).IsInEnum().WithName("Tür");
        RuleFor(x => x.Search).MaximumLength(100).WithName("Arama");
    }
}

public static class TrashErrors
{
    public static readonly Error NotFound = Error.NotFound("trash.not_found", "Çöp kutusunda böyle bir kayıt yok.");

    public static Error AdvisorHasStudents(int count) => Error.Conflict(
        "trash.advisor_has_students",
        $"Bu danışmanın {count} aktif öğrencisi var. Silmeden önce öğrencilerini başka bir danışmana aktarın.");
}
