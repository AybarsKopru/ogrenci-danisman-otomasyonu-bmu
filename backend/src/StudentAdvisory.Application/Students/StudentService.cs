using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Organization;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Students;

/// <summary>
/// Öğrenci kayıtları üzerindeki işlemler.
/// Okuma: Admin/Okul Yetkilisi tüm öğrencileri, danışman yalnızca ŞU AN kendisine atanmış öğrencileri görür
/// (her istekte veritabanından kontrol edilir; TC kimlik no danışmana maskeli gösterilir).
/// Yazma (oluşturma, güncelleme, onay/ret, akademik durum): yalnızca Admin ve Okul Yetkilisi.
/// </summary>
public sealed class StudentService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IIdentityService identity,
    IAccountNotifier notifier,
    INationalIdIndex nationalIdIndex,
    AssignmentService assignments,
    IAuditLog auditLog,
    TimeProvider timeProvider)
{
    public async Task<Result<PagedResult<StudentListItemDto>>> ListAsync(StudentListQuery query, CancellationToken cancellationToken)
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

        var page = await students
            .Select(s => new StudentListRow(
                s.Id,
                s.StudentNumber,
                s.FirstName,
                s.LastName,
                s.Email,
                s.Department!.Name,
                s.Department.Code,
                s.ClassYear,
                s.AcademicStatus,
                s.RegistrationStatus,
                s.SubmittedAt,
                db.AdvisorAssignments
                    .Where(a => a.StudentId == s.Id && a.EndedAt == null)
                    .Select(a => new AdvisorRow(a.AdvisorId, a.Advisor!.Title, a.Advisor.FirstName, a.Advisor.LastName, a.Advisor.Email))
                    .FirstOrDefault()))
            .ToPagedResultAsync(query, cancellationToken);

        return page.Map(row => row.ToDto());
    }

    /// <summary>Öğrenci detayı. Her görüntüleme log'a yazılır (KVKK: kişisel veriye kim, ne zaman erişti).</summary>
    public async Task<Result<StudentDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var accessError = await CheckReadAccessAsync(id, cancellationToken);
        if (accessError is not null)
        {
            return accessError;
        }

        var result = await LoadDetailAsync(id, cancellationToken);
        if (result.IsSuccess)
        {
            await auditLog.WriteAsync(
                new AuditEvent(
                    AuditCategory.DataAccess,
                    AuditActions.StudentViewed,
                    "Students",
                    id.ToString(),
                    id,
                    new { nationalIdShown = !result.Value.Personal.NationalIdMasked }),
                cancellationToken);
        }

        return result;
    }

    /// <summary>Detayı yetki kontrolü ve log olmadan yükler (yalnızca bu servisin kendi işlemlerinden sonra).</summary>
    private async Task<Result<StudentDetailDto>> LoadDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var student = await db.Students.AsNoTracking().WithDetails().SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (student is null)
        {
            return StudentErrors.NotFound;
        }

        var advisor = await db.GetCurrentAdvisorAsync(id, cancellationToken);

        // KVKK: danışmanın TC kimlik numarasını görmesine gerek yok
        return StudentMapper.ToDetail(student, advisor, maskNationalId: !currentUser.IsStaff);
    }

    public async Task<Result<StudentDetailDto>> CreateAsync(CreateStudentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = request.Email.Trim();
        var personal = request.Personal.ToDomain();
        var school = request.School.ToDomain();

        if (!await db.IsDepartmentOpenAsync(school.DepartmentId, cancellationToken))
        {
            return OrganizationErrors.DepartmentUnavailable("school.departmentId");
        }

        if (await identity.EmailExistsAsync(email, cancellationToken))
        {
            return StudentErrors.DuplicateEmail;
        }

        var duplicate = await db.FindDuplicateAsync(nationalIdIndex, personal.NationalId, school.StudentNumber, null, cancellationToken);
        if (duplicate is not null)
        {
            return duplicate;
        }

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        var account = await identity.CreateUserAsync(
            new NewUserAccount(email, $"{personal.FirstName} {personal.LastName}", Roles.Student, Password: null, EmailConfirmed: false),
            cancellationToken);
        if (!account.IsSuccess)
        {
            return account.Error!;
        }

        var student = Student.CreateApproved(
            account.Value,
            email,
            personal,
            school,
            request.Contact.ToDomain(),
            request.Contact.ToGuardians(),
            currentUser.RequiredUserId,
            timeProvider.GetUtcNow());
        db.Students.Add(student);

        // Öğrenci şifresini davet e-postasındaki bağlantıyla kendisi belirler
        await notifier.QueueInvitationAsync(account.Value, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await LoadDetailAsync(student.Id, cancellationToken);
    }

    public async Task<Result<StudentDetailDto>> UpdateAsync(Guid id, UpdateStudentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var student = await db.Students.Include(s => s.Guardians).SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (student is null)
        {
            return StudentErrors.NotFound;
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

        var duplicate = await db.FindDuplicateAsync(nationalIdIndex, personal.NationalId, school.StudentNumber, id, cancellationToken);
        if (duplicate is not null)
        {
            return duplicate;
        }

        student.UpdatePersonalInfo(personal);
        student.UpdateSchoolInfo(school);
        student.UpdateContactInfo(request.Contact.ToDomain());
        student.ReplaceGuardians(request.Contact.ToGuardians());
        await identity.SetFullNameAsync(student.UserId, student.FullName, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await LoadDetailAsync(id, cancellationToken);
    }

    /// <summary>Öğrencinin kendi yaptığı kaydı onaylar; istenirse aynı anda danışman atar.</summary>
    public async Task<Result<StudentDetailDto>> ApproveAsync(Guid id, ApproveStudentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var student = await db.Students.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (student is null)
        {
            return StudentErrors.NotFound;
        }

        if (student.Version != request.Version)
        {
            return StudentErrors.VersionConflict;
        }

        if (student.RegistrationStatus != RegistrationStatus.PendingApproval)
        {
            return StudentErrors.NotPending;
        }

        var account = await identity.FindAsync(student.UserId, cancellationToken);
        if (account is not { EmailConfirmed: true })
        {
            return StudentErrors.EmailNotConfirmed;
        }

        Advisor? advisor = null;
        if (request.AdvisorId is { } advisorId)
        {
            var advisorResult = await assignments.LoadAssignableAdvisorAsync(advisorId, cancellationToken);
            if (!advisorResult.IsSuccess)
            {
                return advisorResult.Error!;
            }

            advisor = advisorResult.Value;
        }

        student.Approve(currentUser.RequiredUserId, timeProvider.GetUtcNow());
        notifier.QueueRegistrationApproved(student.Email, student.FullName);
        if (advisor is not null)
        {
            assignments.AddAssignment(student, advisor, "Kayıt onayıyla birlikte atandı.");
        }

        await db.SaveChangesAsync(cancellationToken);
        return await LoadDetailAsync(id, cancellationToken);
    }

    public async Task<Result<StudentDetailDto>> RejectAsync(Guid id, RejectStudentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var student = await db.Students.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (student is null)
        {
            return StudentErrors.NotFound;
        }

        if (student.Version != request.Version)
        {
            return StudentErrors.VersionConflict;
        }

        if (student.RegistrationStatus != RegistrationStatus.PendingApproval)
        {
            return StudentErrors.NotPending;
        }

        var reason = Text.Clean(request.Reason);
        student.Reject(currentUser.RequiredUserId, reason, timeProvider.GetUtcNow());
        notifier.QueueRegistrationRejected(student.Email, student.FullName, reason);
        await db.SaveChangesAsync(cancellationToken);

        return await LoadDetailAsync(id, cancellationToken);
    }

    /// <summary>Akademik durum değişikliği. Mezun olan veya ayrılan öğrencinin danışman ataması sonlandırılır.</summary>
    public async Task<Result<StudentDetailDto>> ChangeAcademicStatusAsync(Guid id, ChangeAcademicStatusRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var student = await db.Students.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (student is null)
        {
            return StudentErrors.NotFound;
        }

        if (student.Version != request.Version)
        {
            return StudentErrors.VersionConflict;
        }

        if (!student.IsApproved)
        {
            return StudentErrors.NotApproved;
        }

        student.ChangeAcademicStatus(request.Status);
        if (request.Status is AcademicStatus.Graduated or AcademicStatus.Withdrawn)
        {
            var active = await db.AdvisorAssignments.SingleOrDefaultAsync(a => a.StudentId == id && a.EndedAt == null, cancellationToken);
            active?.End(timeProvider.GetUtcNow());
        }

        await db.SaveChangesAsync(cancellationToken);
        return await LoadDetailAsync(id, cancellationToken);
    }

    private async Task<Error?> CheckReadAccessAsync(Guid studentId, CancellationToken cancellationToken)
    {
        if (currentUser.IsStaff)
        {
            return null;
        }

        // Danışman için öğrencinin var olup olmadığı da söylenmez: atanmamışsa her durumda 403
        if (currentUser.IsInRole(Roles.Advisor) && await db.IsCurrentAdvisorAsync(studentId, currentUser.RequiredUserId, cancellationToken))
        {
            return null;
        }

        return StudentErrors.AccessDenied;
    }

    private sealed record AdvisorRow(Guid Id, AcademicTitle Title, string FirstName, string LastName, string Email);

    private sealed record StudentListRow(
        Guid Id,
        string StudentNumber,
        string FirstName,
        string LastName,
        string Email,
        string DepartmentName,
        string DepartmentCode,
        int ClassYear,
        AcademicStatus AcademicStatus,
        RegistrationStatus RegistrationStatus,
        DateTimeOffset SubmittedAt,
        AdvisorRow? Advisor)
    {
        public StudentListItemDto ToDto() => new(
            Id,
            StudentNumber,
            FirstName,
            LastName,
            Email,
            DepartmentName,
            DepartmentCode,
            ClassYear,
            AcademicStatus,
            RegistrationStatus,
            SubmittedAt,
            Advisor is null ? null : new AdvisorRef(Advisor.Id, $"{Advisor.Title.ToDisplayName()} {Advisor.FirstName} {Advisor.LastName}", Advisor.Email));
    }
}
