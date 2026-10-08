using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Organization;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Students;

/// <summary>
/// Öğrencinin kendi kaydı üzerindeki işlemler. Kullanıcı kimliği her zaman token'dan alınır;
/// istekte başka bir öğrencinin kimliğini göndermek mümkün değildir.
/// </summary>
public sealed class MyStudentService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IIdentityService identity,
    INationalIdIndex nationalIdIndex,
    TimeProvider timeProvider)
{
    public async Task<Result<StudentDetailDto>> GetAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequiredUserId;
        var student = await db.Students.AsNoTracking().WithDetails().SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);
        if (student is null)
        {
            return StudentErrors.ProfileNotFound;
        }

        var advisor = await db.GetCurrentAdvisorAsync(student.Id, cancellationToken);
        return StudentMapper.ToDetail(student, advisor, maskNationalId: false);
    }

    /// <summary>İletişim, adres ve veli bilgileri: öğrenci her zaman güncelleyebilir.</summary>
    public async Task<Result<StudentDetailDto>> UpdateContactAsync(UpdateMyContactRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var student = await LoadOwnAsync(includeGuardians: true, cancellationToken);
        if (student is null)
        {
            return StudentErrors.ProfileNotFound;
        }

        if (student.Version != request.Version)
        {
            return StudentErrors.VersionConflict;
        }

        student.UpdateContactInfo(request.Contact.ToDomain());
        student.ReplaceGuardians(request.Contact.ToGuardians());
        await db.SaveChangesAsync(cancellationToken);

        return await GetAsync(cancellationToken);
    }

    /// <summary>Kimlik ve okul bilgileri: yalnızca kayıt onaylanmadan önce (onay bekliyor / reddedildi).</summary>
    public async Task<Result<StudentDetailDto>> UpdateRegistrationAsync(UpdateMyRegistrationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var student = await LoadOwnAsync(includeGuardians: false, cancellationToken);
        if (student is null)
        {
            return StudentErrors.ProfileNotFound;
        }

        if (student.IsApproved)
        {
            return StudentErrors.RegistrationLocked;
        }

        if (student.Version != request.Version)
        {
            return StudentErrors.VersionConflict;
        }

        var personal = request.Personal.ToDomain();
        var school = request.School.ToDomain();

        if (school.DepartmentId != student.DepartmentId && !await db.IsDepartmentOpenAsync(school.DepartmentId, cancellationToken))
        {
            return OrganizationErrors.DepartmentUnavailable("school.departmentId");
        }

        // Başka bir öğrencinin TC / numarasıyla çakışırsa hangi alan olduğu söylenmez
        if (await db.FindDuplicateAsync(nationalIdIndex, personal.NationalId, school.StudentNumber, student.Id, cancellationToken) is not null)
        {
            return StudentErrors.DuplicateRegistration;
        }

        student.UpdatePersonalInfo(personal);
        student.UpdateSchoolInfo(school);
        await identity.SetFullNameAsync(student.UserId, student.FullName, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await GetAsync(cancellationToken);
    }

    /// <summary>Reddedilen kaydı düzeltip tekrar onaya gönderir.</summary>
    public async Task<Result<StudentDetailDto>> ResubmitAsync(ResubmitRegistrationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var student = await LoadOwnAsync(includeGuardians: false, cancellationToken);
        if (student is null)
        {
            return StudentErrors.ProfileNotFound;
        }

        if (student.Version != request.Version)
        {
            return StudentErrors.VersionConflict;
        }

        if (student.RegistrationStatus != RegistrationStatus.Rejected)
        {
            return StudentErrors.NotRejected;
        }

        student.Resubmit(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);

        return await GetAsync(cancellationToken);
    }

    /// <summary>Öğrencinin şu anki danışmanının iletişim ve görüşme bilgileri.</summary>
    public async Task<Result<AdvisorContactDto>> GetAdvisorAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequiredUserId;
        if (!await db.Students.AnyAsync(s => s.UserId == userId, cancellationToken))
        {
            return StudentErrors.ProfileNotFound;
        }

        var advisor = await db.Advisors.AsNoTracking()
            .Include(a => a.Department!)
            .ThenInclude(d => d.Faculty)
            .Where(a => db.AdvisorAssignments.Any(x => x.AdvisorId == a.Id && x.EndedAt == null && x.Student!.UserId == userId))
            .SingleOrDefaultAsync(cancellationToken);
        if (advisor is null)
        {
            return StudentErrors.NoAdvisor;
        }

        var department = advisor.Department!;
        return new AdvisorContactDto(
            advisor.FullName,
            advisor.Title,
            advisor.Email,
            advisor.OfficePhone,
            advisor.OfficeLocation,
            advisor.OfficeHours,
            new DepartmentRef(department.Id, department.Name, department.Code, department.FacultyId, department.Faculty!.Name));
    }

    private Task<Student?> LoadOwnAsync(bool includeGuardians, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequiredUserId;
        IQueryable<Student> query = includeGuardians ? db.Students.Include(s => s.Guardians) : db.Students;
        return query.SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);
    }
}
