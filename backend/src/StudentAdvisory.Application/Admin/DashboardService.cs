using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Admin;

/// <summary>Admin panelinin özet verileri. Her çağrıda veritabanından güncel olarak hesaplanır.</summary>
public sealed class DashboardService(IAppDbContext db, IIdentityService identity, TimeProvider timeProvider)
{
    private const int TopCount = 10;

    public async Task<DashboardDto> GetAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        return new DashboardDto(
            await identity.GetStatisticsAsync(cancellationToken),
            await GetStudentStatisticsAsync(now, cancellationToken),
            await GetAdvisorStatisticsAsync(cancellationToken),
            await GetDepartmentLoadsAsync(cancellationToken),
            await GetRecentAssignmentsAsync(cancellationToken),
            await db.StudentImports.AsNoTracking()
                .OrderByDescending(i => i.RequestedAt)
                .Select(i => new LastImportDto(i.Id, i.Status, i.RequestedAt, i.CompletedAt, i.TotalRows))
                .FirstOrDefaultAsync(cancellationToken),
            await GetSecurityStatisticsAsync(now, cancellationToken),
            now);
    }

    private async Task<StudentStatisticsDto> GetStudentStatisticsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var students = db.Students.AsNoTracking();
        var byRegistration = await students
            .GroupBy(s => s.RegistrationStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var byAcademic = await students
            .Where(s => s.RegistrationStatus == RegistrationStatus.Approved)
            .GroupBy(s => s.AcademicStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int Registration(RegistrationStatus status) => byRegistration.Where(g => g.Status == status).Sum(g => g.Count);

        var withoutAdvisor = await students.CountAsync(
            s => s.RegistrationStatus == RegistrationStatus.Approved
                && (s.AcademicStatus == AcademicStatus.Active || s.AcademicStatus == AcademicStatus.Frozen)
                && !db.AdvisorAssignments.Any(a => a.StudentId == s.Id && a.EndedAt == null),
            cancellationToken);
        var incompleteContact = await students.CountAsync(s => s.Phone == null || !s.Guardians.Any(), cancellationToken);
        var weekAgo = now.AddDays(-7);
        var recent = await students.CountAsync(s => s.SubmittedAt >= weekAgo, cancellationToken);

        return new StudentStatisticsDto(
            byRegistration.Sum(g => g.Count),
            Registration(RegistrationStatus.PendingApproval),
            Registration(RegistrationStatus.Rejected),
            Registration(RegistrationStatus.Approved),
            Enum.GetValues<AcademicStatus>().ToDictionary(s => s.ToString(), s => byAcademic.Where(g => g.Status == s).Sum(g => g.Count)),
            withoutAdvisor,
            incompleteContact,
            recent);
    }

    private async Task<AdvisorStatisticsDto> GetAdvisorStatisticsAsync(CancellationToken cancellationToken)
    {
        var loads = await db.Advisors.AsNoTracking()
            .Where(a => a.DeletedAt == null)
            .Select(a => new
            {
                a.Id,
                a.Title,
                a.FirstName,
                a.LastName,
                Department = a.Department!.Name,
                ActiveStudents = db.AdvisorAssignments.Count(x => x.AdvisorId == a.Id && x.EndedAt == null),
            })
            .ToListAsync(cancellationToken);

        return new AdvisorStatisticsDto(
            loads.Count,
            loads.Count(l => l.ActiveStudents == 0),
            loads.Count == 0 ? 0 : Math.Round(loads.Average(l => l.ActiveStudents), 1),
            loads.Count == 0 ? 0 : loads.Max(l => l.ActiveStudents),
            [
                .. loads
                    .OrderByDescending(l => l.ActiveStudents)
                    .ThenBy(l => l.LastName, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: false))
                    .Take(TopCount)
                    .Select(l => new AdvisorLoadDto(l.Id, $"{l.Title.ToDisplayName()} {l.FirstName} {l.LastName}", l.Department, l.ActiveStudents)),
            ]);
    }

    private async Task<IReadOnlyList<DepartmentLoadDto>> GetDepartmentLoadsAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Departments.AsNoTracking()
            .Select(d => new
            {
                d.Id,
                d.Name,
                Faculty = d.Faculty!.Name,
                ActiveStudents = db.Students.Count(s => s.DepartmentId == d.Id
                    && s.RegistrationStatus == RegistrationStatus.Approved
                    && (s.AcademicStatus == AcademicStatus.Active || s.AcademicStatus == AcademicStatus.Frozen)),
                Advisors = db.Advisors.Count(a => a.DepartmentId == d.Id && a.DeletedAt == null),
            })
            .OrderByDescending(d => d.ActiveStudents)
            .ThenBy(d => d.Name)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(d => new DepartmentLoadDto(d.Id, d.Name, d.Faculty, d.ActiveStudents, d.Advisors))];
    }

    private async Task<IReadOnlyList<RecentAssignmentDto>> GetRecentAssignmentsAsync(CancellationToken cancellationToken)
    {
        var rows = await db.AdvisorAssignments.AsNoTracking()
            .OrderByDescending(a => a.StartedAt)
            .Take(TopCount)
            .Select(a => new
            {
                a.StudentId,
                StudentFirstName = a.Student!.FirstName,
                StudentLastName = a.Student.LastName,
                a.Student.StudentNumber,
                ToTitle = a.Advisor!.Title,
                ToFirstName = a.Advisor.FirstName,
                ToLastName = a.Advisor.LastName,
                a.Reason,
                a.AssignedByUserId,
                a.StartedAt,
                Previous = db.AdvisorAssignments
                    .Where(p => p.StudentId == a.StudentId && p.StartedAt < a.StartedAt)
                    .OrderByDescending(p => p.StartedAt)
                    .Select(p => new { p.Advisor!.Title, p.Advisor.FirstName, p.Advisor.LastName })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var assigners = await identity.FindManyAsync([.. rows.Select(r => r.AssignedByUserId).Distinct()], cancellationToken);
        return
        [
            .. rows.Select(r => new RecentAssignmentDto(
                r.StudentId,
                $"{r.StudentFirstName} {r.StudentLastName}",
                r.StudentNumber,
                r.Previous is not null,
                r.Previous is null ? null : $"{r.Previous.Title.ToDisplayName()} {r.Previous.FirstName} {r.Previous.LastName}",
                $"{r.ToTitle.ToDisplayName()} {r.ToFirstName} {r.ToLastName}",
                r.Reason,
                assigners.TryGetValue(r.AssignedByUserId, out var user) ? user.FullName : "Bilinmeyen kullanıcı",
                r.StartedAt)),
        ];
    }

    private async Task<SecurityStatisticsDto> GetSecurityStatisticsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var dayAgo = now.AddDays(-1);
        var weekAgo = now.AddDays(-7);
        var security = db.AuditLogs.AsNoTracking().Where(l => l.Category == AuditCategory.Security);
        return new SecurityStatisticsDto(
            await security.CountAsync(l => l.Action == AuditActions.LoginFailed && l.Timestamp >= dayAgo, cancellationToken),
            await security.CountAsync(l => l.Action == AuditActions.LockedOut && l.Timestamp >= dayAgo, cancellationToken),
            await security.CountAsync(l => l.Action == AuditActions.SessionTheftSuspected && l.Timestamp >= weekAgo, cancellationToken));
    }
}
