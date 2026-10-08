using FluentValidation;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Organization;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Advisors;

public sealed record CreateAdvisorRequest(
    string Email,
    AcademicTitle Title,
    string FirstName,
    string LastName,
    Guid DepartmentId,
    string? OfficePhone,
    string? OfficeLocation,
    string? OfficeHours);

public sealed record UpdateAdvisorRequest(
    AcademicTitle Title,
    string FirstName,
    string LastName,
    Guid DepartmentId,
    string? OfficePhone,
    string? OfficeLocation,
    string? OfficeHours,
    uint Version);

/// <summary>Danışmanın kendi güncelleyebildiği alanlar.</summary>
public sealed record UpdateMyAdvisorProfileRequest(string? OfficePhone, string? OfficeLocation, string? OfficeHours, uint Version);

public sealed record AdvisorListQuery : IPagedQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;

    /// <summary>Ad, soyad veya e-postada arar.</summary>
    public string? Search { get; init; }

    public Guid? FacultyId { get; init; }
    public Guid? DepartmentId { get; init; }
}

public sealed record AdvisorListItemDto(
    Guid Id,
    string FullName,
    AcademicTitle Title,
    string FirstName,
    string LastName,
    string Email,
    DepartmentRef Department,
    int ActiveStudentCount,
    bool IsActive);

public sealed record AdvisorDetailDto(
    Guid Id,
    Guid UserId,
    string FullName,
    AcademicTitle Title,
    string FirstName,
    string LastName,
    string Email,
    DepartmentRef Department,
    string? OfficePhone,
    string? OfficeLocation,
    string? OfficeHours,
    int ActiveStudentCount,
    bool IsActive,
    uint Version);

public sealed class CreateAdvisorRequestValidator : AbstractValidator<CreateAdvisorRequest>
{
    public CreateAdvisorRequestValidator()
    {
        RuleFor(x => x.Email).Email().WithName("E-posta");
        RuleFor(x => x.Title).IsInEnum().WithName("Unvan");
        RuleFor(x => x.FirstName).PersonName().WithName("Ad");
        RuleFor(x => x.LastName).PersonName().WithName("Soyad");
        RuleFor(x => x.DepartmentId).NotEmpty().WithName("Bölüm");
        RuleFor(x => x.OfficePhone).OptionalPhone().WithName("Ofis telefonu");
        RuleFor(x => x.OfficeLocation).MaximumLength(100).WithName("Ofis");
        RuleFor(x => x.OfficeHours).MaximumLength(500).WithName("Görüşme saatleri");
    }
}

public sealed class UpdateAdvisorRequestValidator : AbstractValidator<UpdateAdvisorRequest>
{
    public UpdateAdvisorRequestValidator()
    {
        RuleFor(x => x.Title).IsInEnum().WithName("Unvan");
        RuleFor(x => x.FirstName).PersonName().WithName("Ad");
        RuleFor(x => x.LastName).PersonName().WithName("Soyad");
        RuleFor(x => x.DepartmentId).NotEmpty().WithName("Bölüm");
        RuleFor(x => x.OfficePhone).OptionalPhone().WithName("Ofis telefonu");
        RuleFor(x => x.OfficeLocation).MaximumLength(100).WithName("Ofis");
        RuleFor(x => x.OfficeHours).MaximumLength(500).WithName("Görüşme saatleri");
    }
}

public sealed class UpdateMyAdvisorProfileRequestValidator : AbstractValidator<UpdateMyAdvisorProfileRequest>
{
    public UpdateMyAdvisorProfileRequestValidator()
    {
        RuleFor(x => x.OfficePhone).OptionalPhone().WithName("Ofis telefonu");
        RuleFor(x => x.OfficeLocation).MaximumLength(100).WithName("Ofis");
        RuleFor(x => x.OfficeHours).MaximumLength(500).WithName("Görüşme saatleri");
    }
}

public sealed class AdvisorListQueryValidator : AbstractValidator<AdvisorListQuery>
{
    public AdvisorListQueryValidator()
    {
        this.AddPagingRules();
        RuleFor(x => x.Search).MaximumLength(100).WithName("Arama");
    }
}

public static class AdvisorErrors
{
    public static readonly Error NotFound = Error.NotFound("advisor.not_found", "Danışman bulunamadı.");

    public static readonly Error ProfileNotFound =
        Error.NotFound("advisor.profile_not_found", "Hesabınıza bağlı bir danışman kaydı bulunamadı.");

    public static readonly Error DuplicateEmail = Error.Conflict("advisor.duplicate_email", "Bu e-posta adresiyle kayıtlı bir hesap var.");

    public static readonly Error VersionConflict = Error.Conflict(
        "concurrency.conflict",
        "Kayıt siz düzenlerken başka biri tarafından değiştirildi. Lütfen sayfayı yenileyip tekrar deneyin.");
}
