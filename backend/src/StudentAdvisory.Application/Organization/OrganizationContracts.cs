using FluentValidation;
using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Application.Organization;

public sealed record DepartmentDto(Guid Id, string Name, string Code, bool IsActive);

public sealed record FacultyDto(Guid Id, string Name, bool IsActive, IReadOnlyList<DepartmentDto> Departments);

/// <summary>Öğrenci/danışman kayıtlarında gösterilen bölüm özeti.</summary>
public sealed record DepartmentRef(Guid Id, string Name, string Code, Guid FacultyId, string FacultyName);

public sealed record CreateFacultyRequest(string Name);

public sealed record UpdateFacultyRequest(string Name, bool IsActive);

public sealed record CreateDepartmentRequest(Guid FacultyId, string Name, string Code);

public sealed record UpdateDepartmentRequest(string Name, string Code, bool IsActive);

internal static class OrganizationRules
{
    public const int NameMaxLength = 200;

    public static IRuleBuilderOptions<T, string> UnitName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(NameMaxLength).WithName("Ad");

    public static IRuleBuilderOptions<T, string> DepartmentCode<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .Matches("^[A-Za-z0-9]{2,10}$")
            .WithMessage("'{PropertyName}' 2-10 karakter, yalnızca harf ve rakam olmalı.")
            .WithName("Bölüm kodu");
}

public sealed class CreateFacultyRequestValidator : AbstractValidator<CreateFacultyRequest>
{
    public CreateFacultyRequestValidator() => RuleFor(x => x.Name).UnitName();
}

public sealed class UpdateFacultyRequestValidator : AbstractValidator<UpdateFacultyRequest>
{
    public UpdateFacultyRequestValidator() => RuleFor(x => x.Name).UnitName();
}

public sealed class CreateDepartmentRequestValidator : AbstractValidator<CreateDepartmentRequest>
{
    public CreateDepartmentRequestValidator()
    {
        RuleFor(x => x.FacultyId).NotEmpty().WithName("Fakülte");
        RuleFor(x => x.Name).UnitName();
        RuleFor(x => x.Code).DepartmentCode();
    }
}

public sealed class UpdateDepartmentRequestValidator : AbstractValidator<UpdateDepartmentRequest>
{
    public UpdateDepartmentRequestValidator()
    {
        RuleFor(x => x.Name).UnitName();
        RuleFor(x => x.Code).DepartmentCode();
    }
}

internal static class OrganizationErrors
{
    public static readonly Error FacultyNotFound = Error.NotFound("faculty.not_found", "Fakülte bulunamadı.");
    public static readonly Error DepartmentNotFound = Error.NotFound("department.not_found", "Bölüm bulunamadı.");
    public static readonly Error DuplicateFacultyName = Error.Conflict("faculty.duplicate_name", "Bu adla bir fakülte zaten var.");
    public static readonly Error DuplicateDepartmentName = Error.Conflict("department.duplicate_name", "Bu fakültede aynı adla bir bölüm zaten var.");
    public static readonly Error DuplicateDepartmentCode = Error.Conflict("department.duplicate_code", "Bu bölüm kodu başka bir bölümde kullanılıyor.");

    public static Error DepartmentUnavailable(string field) =>
        Error.Validation("department.unavailable", field, "Seçilen bölüm bulunamadı veya kayda kapalı.");
}
