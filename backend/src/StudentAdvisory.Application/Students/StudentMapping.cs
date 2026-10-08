using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Organization;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Students;

/// <summary>Formdan gelen girdileri temizleyip (boşluk, telefon biçimi) domain modeline çevirir.</summary>
internal static class StudentInputMapper
{
    public static PersonalDetails ToDomain(this PersonalInfoInput input) => new(
        Text.Clean(input.FirstName),
        Text.Clean(input.LastName),
        input.NationalId.Trim(),
        input.BirthDate,
        Text.CleanOptional(input.BirthPlace),
        input.Gender,
        input.Nationality.Trim().ToUpperInvariant());

    public static SchoolDetails ToDomain(this SchoolInfoInput input) => new(
        input.StudentNumber.Trim(),
        input.DepartmentId,
        input.ClassYear,
        input.EnrollmentDate);

    public static ContactDetails ToDomain(this ContactInfoInput input) => new(
        PhoneNumber.Normalize(input.Phone),
        Text.CleanOptional(input.Address.City),
        Text.CleanOptional(input.Address.District),
        Text.CleanOptional(input.Address.AddressLine),
        Text.CleanOptional(input.Address.PostalCode));

    public static IReadOnlyList<GuardianDetails> ToGuardians(this ContactInfoInput input) =>
    [
        .. input.Guardians.Select(g => new GuardianDetails(
            g.Relationship,
            Text.Clean(g.FullName),
            PhoneNumber.Normalize(g.Phone),
            Text.CleanOptional(g.Email),
            g.IsEmergencyContact)),
    ];
}

internal static class StudentMapper
{
    /// <summary>Detay için öğrenciyi bölüm, fakülte ve veli bilgileriyle birlikte yükler.</summary>
    public static IQueryable<Student> WithDetails(this IQueryable<Student> query) =>
        query.Include(s => s.Department!).ThenInclude(d => d.Faculty).Include(s => s.Guardians);

    public static StudentDetailDto ToDetail(Student student, AdvisorRef? currentAdvisor, bool maskNationalId)
    {
        var department = student.Department ?? throw new InvalidOperationException("Bölüm yüklenmemiş.");
        var faculty = department.Faculty ?? throw new InvalidOperationException("Fakülte yüklenmemiş.");

        return new StudentDetailDto(
            student.Id,
            student.Email,
            new PersonalInfoDto(
                student.FirstName,
                student.LastName,
                maskNationalId ? TurkishNationalId.Mask(student.NationalId) : student.NationalId,
                maskNationalId,
                student.BirthDate,
                student.BirthPlace,
                student.Gender,
                student.Nationality),
            new SchoolInfoDto(
                student.StudentNumber,
                new DepartmentRef(department.Id, department.Name, department.Code, faculty.Id, faculty.Name),
                student.ClassYear,
                student.EnrollmentDate),
            new ContactInfoDto(
                student.Phone,
                new AddressDto(student.City, student.District, student.AddressLine, student.PostalCode),
                [
                    .. student.Guardians
                        .OrderBy(g => g.DisplayOrder)
                        .Select(g => new GuardianDto(g.Id, g.Relationship, g.FullName, g.Phone, g.Email, g.IsEmergencyContact)),
                ],
                student.IsContactInfoComplete),
            student.AcademicStatus,
            new RegistrationInfoDto(
                student.RegistrationStatus,
                student.SubmittedAt,
                student.ReviewedAt,
                student.RejectionReason,
                student.KvkkConsentVersion,
                student.KvkkConsentedAt),
            currentAdvisor,
            student.CreatedAt,
            student.UpdatedAt,
            student.Version);
    }
}

internal static class AssignmentQueries
{
    /// <summary>Öğrencinin şu anki (aktif) danışmanı; yoksa null.</summary>
    public static async Task<AdvisorRef?> GetCurrentAdvisorAsync(this IAppDbContext db, Guid studentId, CancellationToken cancellationToken)
    {
        var row = await db.AdvisorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.EndedAt == null)
            .Select(a => new { a.Advisor!.Id, a.Advisor.Title, a.Advisor.FirstName, a.Advisor.LastName, a.Advisor.Email })
            .SingleOrDefaultAsync(cancellationToken);

        return row is null ? null : new AdvisorRef(row.Id, $"{row.Title.ToDisplayName()} {row.FirstName} {row.LastName}", row.Email);
    }

    /// <summary>Kullanıcı (danışman) bu öğrencinin şu anki danışmanı mı?</summary>
    public static Task<bool> IsCurrentAdvisorAsync(this IAppDbContext db, Guid studentId, Guid advisorUserId, CancellationToken cancellationToken) =>
        db.AdvisorAssignments.AnyAsync(
            a => a.StudentId == studentId && a.EndedAt == null && a.Advisor!.UserId == advisorUserId,
            cancellationToken);
}
