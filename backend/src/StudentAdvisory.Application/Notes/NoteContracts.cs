using FluentValidation;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Notes;

public sealed record CreateNoteRequest(NoteType Type, DateOnly? MeetingDate, string Subject, string Content);

public sealed record UpdateNoteRequest(NoteType Type, DateOnly? MeetingDate, string Subject, string Content, uint Version);

public sealed record NoteListQuery : IPagedQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public NoteType? Type { get; init; }
}

public sealed record NoteAuthorDto(Guid AdvisorId, string FullName);

/// <param name="CanEdit">Notu yalnızca yazan danışman düzenleyebilir; öğrenci aktarıldıysa yeni danışman eski notları yalnızca okur.</param>
public sealed record NoteDto(
    Guid Id,
    NoteType Type,
    DateOnly? MeetingDate,
    string Subject,
    string Content,
    NoteAuthorDto Author,
    bool CanEdit,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    uint Version);

internal static class NoteRules
{
    public static void AddNoteRules<T>(
        this AbstractValidator<T> validator,
        TimeProvider timeProvider,
        System.Linq.Expressions.Expression<Func<T, NoteType>> type,
        System.Linq.Expressions.Expression<Func<T, DateOnly?>> meetingDate,
        System.Linq.Expressions.Expression<Func<T, string>> subject,
        System.Linq.Expressions.Expression<Func<T, string>> content)
    {
        var getType = type.Compile();
        validator.RuleFor(type).IsInEnum().WithName("Not türü");
        validator.RuleFor(meetingDate)
            .NotNull()
            .When(x => getType(x).IsInteraction())
            .WithMessage("Görüşme notlarında görüşme tarihi zorunludur.")
            .WithName("Görüşme tarihi");
        validator.RuleFor(meetingDate)
            .Must(date =>
            {
                var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
                return date is null || (date <= today.AddDays(1) && date >= today.AddYears(-10));
            })
            .WithMessage("Görüşme tarihi gelecekte veya 10 yıldan eski olamaz.")
            .WithName("Görüşme tarihi");
        validator.RuleFor(subject).NotEmpty().MaximumLength(AdvisorNote.SubjectMaxLength).WithName("Konu");
        validator.RuleFor(content).NotEmpty().MaximumLength(AdvisorNote.ContentMaxLength).WithName("Not");
    }
}

public sealed class CreateNoteRequestValidator : AbstractValidator<CreateNoteRequest>
{
    public CreateNoteRequestValidator(TimeProvider timeProvider) =>
        this.AddNoteRules(timeProvider, x => x.Type, x => x.MeetingDate, x => x.Subject, x => x.Content);
}

public sealed class UpdateNoteRequestValidator : AbstractValidator<UpdateNoteRequest>
{
    public UpdateNoteRequestValidator(TimeProvider timeProvider) =>
        this.AddNoteRules(timeProvider, x => x.Type, x => x.MeetingDate, x => x.Subject, x => x.Content);
}

public sealed class NoteListQueryValidator : AbstractValidator<NoteListQuery>
{
    public NoteListQueryValidator()
    {
        this.AddPagingRules();
        RuleFor(x => x.Type).IsInEnum().WithName("Not türü");
    }
}

public static class NoteErrors
{
    public static readonly Error AccessDenied = Error.Forbidden(
        "note.access_denied",
        "Notları yalnızca öğrencinin şu anki danışmanı görebilir.");

    public static readonly Error NotFound = Error.NotFound("note.not_found", "Not bulunamadı.");

    public static readonly Error NotAuthor = Error.Forbidden(
        "note.not_author",
        "Bu notu başka bir danışman yazdı; yalnızca okuyabilirsiniz.");

    public static readonly Error VersionConflict = Error.Conflict(
        "concurrency.conflict",
        "Not siz düzenlerken değiştirildi. Lütfen sayfayı yenileyip tekrar deneyin.");
}
