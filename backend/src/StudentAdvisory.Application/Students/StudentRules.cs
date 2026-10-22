using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Application.Students;

/// <summary>Öğrenci kayıtlarında tekrar eden kontroller.</summary>
internal static class StudentRules
{
    /// <summary>Aynı TC veya öğrenci numarasıyla başka bir öğrenci var mı?</summary>
    public static async Task<Error?> FindDuplicateAsync(
        this IAppDbContext db,
        INationalIdIndex nationalIdIndex,
        string nationalId,
        string studentNumber,
        Guid? excludeStudentId,
        CancellationToken cancellationToken)
    {
        var nationalIdHash = nationalIdIndex.Compute(nationalId);
        if (await db.Students.IgnoreQueryFilters().AnyAsync(s => s.NationalIdHash == nationalIdHash && s.Id != excludeStudentId, cancellationToken))
        {
            return StudentErrors.DuplicateNationalId;
        }

        if (await db.Students.IgnoreQueryFilters().AnyAsync(s => s.StudentNumber == studentNumber && s.Id != excludeStudentId, cancellationToken))
        {
            return StudentErrors.DuplicateStudentNumber;
        }

        return null;
    }

    /// <summary>Bölüm var ve kayda açık mı (bölüm ve fakültesi aktif)?</summary>
    public static Task<bool> IsDepartmentOpenAsync(this IAppDbContext db, Guid departmentId, CancellationToken cancellationToken) =>
        db.Departments.AnyAsync(d => d.Id == departmentId && d.IsActive && d.Faculty!.IsActive, cancellationToken);
}
