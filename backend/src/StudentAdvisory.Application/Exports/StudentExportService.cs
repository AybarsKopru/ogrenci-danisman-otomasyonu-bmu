using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Exports;

/// <summary>
/// Öğrenci listesini Excel veya PDF olarak dışa aktarır. Görünürlük kuralı listeyle aynıdır:
/// danışman yalnızca şu an kendisine atanmış öğrencileri, Admin ve Okul Yetkilisi tümünü dışa aktarabilir.
/// </summary>
public sealed class StudentExportService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IIdentityService identity,
    INationalIdIndex nationalIdIndex,
    IStudentExportRenderer renderer,
    IOptions<ExportOptions> options,
    IAuditLog auditLog,
    TimeProvider timeProvider)
{
    public async Task<Result<ExportFile>> ExportAsync(StudentExportQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var students = db.VisibleTo(currentUser);
        if (students is null)
        {
            return StudentErrors.AccessDenied;
        }

        students = students
            .ApplyFilter(db, query, nationalIdIndex, allowNationalIdSearch: currentUser.IsStaff)
            .ApplySort(query.Sort);

        var maxRows = options.Value.MaxRows;
        var count = await students.CountAsync(cancellationToken);
        if (count > maxRows)
        {
            return ExportErrors.TooManyRows(count, maxRows);
        }

        var rows = await students
            .Select(s => new
            {
                s.StudentNumber,
                s.FirstName,
                s.LastName,
                Faculty = s.Department!.Faculty!.Name,
                Department = s.Department.Name,
                s.ClassYear,
                s.AcademicStatus,
                s.RegistrationStatus,
                s.Phone,
                s.Email,
                Advisor = db.AdvisorAssignments
                    .Where(a => a.StudentId == s.Id && a.EndedAt == null)
                    .Select(a => new { a.Advisor!.Title, a.Advisor.FirstName, a.Advisor.LastName })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var generatedAt = timeProvider.GetUtcNow();
        var generatedBy = (await identity.FindAsync(currentUser.RequiredUserId, cancellationToken))?.FullName ?? "Bilinmeyen kullanıcı";
        var document = new StudentExportDocument(
            currentUser.IsStaff ? "Öğrenci Listesi" : "Danışmanlık Öğrencilerim",
            generatedBy,
            generatedAt,
            await DescribeFilterAsync(query, cancellationToken),
            [
                .. rows.Select(r => new StudentExportRow(
                    r.StudentNumber,
                    r.FirstName,
                    r.LastName,
                    r.Faculty,
                    r.Department,
                    r.ClassYear,
                    r.AcademicStatus.ToDisplayName(),
                    r.RegistrationStatus.ToDisplayName(),
                    r.Phone,
                    r.Email,
                    r.Advisor is null ? null : $"{r.Advisor.Title.ToDisplayName()} {r.Advisor.FirstName} {r.Advisor.LastName}")),
            ]);

        // Toplu kişisel veri çıkışı: kim, hangi biçimde, hangi filtreyle, kaç öğrenci
        await auditLog.WriteAsync(
            new AuditEvent(
                AuditCategory.DataAccess,
                AuditActions.StudentsExported,
                "Students",
                "export",
                Details: new { format = query.Format.ToString(), rowCount = document.Rows.Count, filters = document.FilterSummary }),
            cancellationToken);

        var date = TurkeyTime.ToLocal(generatedAt).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return query.Format == ExportFormat.Pdf
            ? new ExportFile($"ogrenci-listesi-{date}.pdf", "application/pdf", renderer.RenderPdf(document))
            : new ExportFile(
                $"ogrenci-listesi-{date}.xlsx",
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                renderer.RenderExcel(document));
    }

    /// <summary>Uygulanan filtrelerin okunabilir açıklaması (dosyanın başına yazılır).</summary>
    private async Task<IReadOnlyList<string>> DescribeFilterAsync(StudentFilter filter, CancellationToken cancellationToken)
    {
        var parts = new List<string>();
        if (filter.FacultyId is { } facultyId)
        {
            parts.Add("Fakülte: " + await db.Faculties.Where(f => f.Id == facultyId).Select(f => f.Name).FirstOrDefaultAsync(cancellationToken));
        }

        if (filter.DepartmentId is { } departmentId)
        {
            parts.Add("Bölüm: " + await db.Departments.Where(d => d.Id == departmentId).Select(d => d.Name).FirstOrDefaultAsync(cancellationToken));
        }

        if (filter.ClassYear is { } classYear)
        {
            parts.Add(classYear == 0 ? "Sınıf: Hazırlık" : $"Sınıf: {classYear}");
        }

        if (filter.AcademicStatus is { } academicStatus)
        {
            parts.Add("Akademik durum: " + academicStatus.ToDisplayName());
        }

        if (filter.RegistrationStatus is { } registrationStatus)
        {
            parts.Add("Kayıt durumu: " + registrationStatus.ToDisplayName());
        }

        if (filter.AdvisorId is { } advisorId)
        {
            var advisor = await db.Advisors.AsNoTracking().FirstOrDefaultAsync(a => a.Id == advisorId, cancellationToken);
            parts.Add("Danışman: " + advisor?.FullName);
        }

        if (filter.HasAdvisor is { } hasAdvisor)
        {
            parts.Add(hasAdvisor ? "Danışmanı olanlar" : "Danışmanı olmayanlar");
        }

        // Arama terimi (TC olabilir) dosyaya yazılmaz
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            parts.Add("Arama filtresi uygulandı");
        }

        return parts;
    }
}
