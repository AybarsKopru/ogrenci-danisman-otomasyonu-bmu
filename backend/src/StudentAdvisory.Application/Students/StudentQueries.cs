using FluentValidation;
using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Students;

/// <summary>Öğrenci listesi, dışa aktarma ve raporların ortak filtreleri.</summary>
public record StudentFilter
{
    /// <summary>Ad, soyad, öğrenci no veya e-postada arar. Öğrenci İşleri 11 haneli TC ile de arayabilir.</summary>
    public string? Search { get; init; }

    public Guid? FacultyId { get; init; }
    public Guid? DepartmentId { get; init; }
    public int? ClassYear { get; init; }
    public AcademicStatus? AcademicStatus { get; init; }
    public RegistrationStatus? RegistrationStatus { get; init; }
    public Guid? AdvisorId { get; init; }

    /// <summary>true: danışmanı olanlar, false: danışmanı olmayanlar.</summary>
    public bool? HasAdvisor { get; init; }

    /// <summary>name, -name, studentNumber, -studentNumber, submittedAt, -submittedAt, classYear, -classYear</summary>
    public string? Sort { get; init; }
}

public sealed class StudentFilterValidator : AbstractValidator<StudentFilter>
{
    public static readonly IReadOnlySet<string> SortOptions = new HashSet<string>(StringComparer.Ordinal)
    {
        "name", "-name", "studentNumber", "-studentNumber", "submittedAt", "-submittedAt", "classYear", "-classYear",
    };

    public StudentFilterValidator()
    {
        RuleFor(x => x.Search).MaximumLength(100).WithName("Arama");
        RuleFor(x => x.ClassYear).InclusiveBetween(0, Student.MaxClassYear).WithName("Sınıf");
        RuleFor(x => x.AcademicStatus).IsInEnum().WithName("Akademik durum");
        RuleFor(x => x.RegistrationStatus).IsInEnum().WithName("Kayıt durumu");
        RuleFor(x => x.Sort)
            .Must(sort => sort is null || SortOptions.Contains(sort))
            .WithMessage($"Geçersiz sıralama. Kullanılabilir: {string.Join(", ", SortOptions)}")
            .WithName("Sıralama");
    }
}

internal static class StudentQueries
{
    /// <summary>
    /// Kullanıcının görebileceği öğrenciler: Admin ve Okul Yetkilisi tümünü, danışman yalnızca ŞU AN kendisine
    /// atanmış olanları görür. Diğer roller için null döner (erişim yok).
    /// </summary>
    public static IQueryable<Student>? VisibleTo(this IAppDbContext db, ICurrentUser user)
    {
        var students = db.Students.AsNoTracking();
        if (user.IsStaff)
        {
            return students;
        }

        if (!user.IsInRole(Roles.Advisor))
        {
            return null;
        }

        var userId = user.RequiredUserId;
        return students.Where(s => db.AdvisorAssignments.Any(a => a.StudentId == s.Id && a.EndedAt == null && a.Advisor!.UserId == userId));
    }

    public static IQueryable<Student> ApplyFilter(
        this IQueryable<Student> students,
        IAppDbContext db,
        StudentFilter filter,
        INationalIdIndex nationalIdIndex,
        bool allowNationalIdSearch)
    {
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            if (allowNationalIdSearch && TurkishNationalId.IsValid(term))
            {
                // TC şifreli saklandığı için anahtarlı özeti üzerinden birebir eşleşme aranır
                var hash = nationalIdIndex.Compute(term);
                students = students.Where(s => s.NationalIdHash == hash);
            }
            else
            {
                var pattern = LikePattern.Contains(SearchText.Fold(term));
                students = students.Where(s => EF.Functions.Like(s.SearchText, pattern, LikePattern.EscapeCharacter));
            }
        }

        if (filter.FacultyId is { } facultyId)
        {
            students = students.Where(s => s.Department!.FacultyId == facultyId);
        }

        if (filter.DepartmentId is { } departmentId)
        {
            students = students.Where(s => s.DepartmentId == departmentId);
        }

        if (filter.ClassYear is { } classYear)
        {
            students = students.Where(s => s.ClassYear == classYear);
        }

        if (filter.AcademicStatus is { } academicStatus)
        {
            students = students.Where(s => s.AcademicStatus == academicStatus);
        }

        if (filter.RegistrationStatus is { } registrationStatus)
        {
            students = students.Where(s => s.RegistrationStatus == registrationStatus);
        }

        if (filter.AdvisorId is { } advisorId)
        {
            students = students.Where(s => db.AdvisorAssignments.Any(a => a.StudentId == s.Id && a.EndedAt == null && a.AdvisorId == advisorId));
        }

        if (filter.HasAdvisor is { } hasAdvisor)
        {
            students = students.Where(s => db.AdvisorAssignments.Any(a => a.StudentId == s.Id && a.EndedAt == null) == hasAdvisor);
        }

        return students;
    }

    public static IQueryable<Student> ApplySort(this IQueryable<Student> students, string? sort)
    {
        var ordered = sort switch
        {
            "-name" => students.OrderByDescending(s => s.LastName).ThenByDescending(s => s.FirstName),
            "studentNumber" => students.OrderBy(s => s.StudentNumber),
            "-studentNumber" => students.OrderByDescending(s => s.StudentNumber),
            "submittedAt" => students.OrderBy(s => s.SubmittedAt),
            "-submittedAt" => students.OrderByDescending(s => s.SubmittedAt),
            "classYear" => students.OrderBy(s => s.ClassYear).ThenBy(s => s.LastName),
            "-classYear" => students.OrderByDescending(s => s.ClassYear).ThenBy(s => s.LastName),
            _ => students.OrderBy(s => s.LastName).ThenBy(s => s.FirstName),
        };

        // Aynı değerli kayıtlarda sayfalar arası tutarlı sıra için
        return ordered.ThenBy(s => s.Id);
    }
}
