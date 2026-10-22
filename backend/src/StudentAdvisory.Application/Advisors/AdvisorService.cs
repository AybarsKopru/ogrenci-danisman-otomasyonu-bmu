using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Organization;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Advisors;

/// <summary>
/// Danışman kayıtları. Listeleme/görüntüleme: Admin ve Okul Yetkilisi. Oluşturma/güncelleme: Admin.
/// Danışman kendi ofis ve görüşme bilgilerini <see cref="UpdateMineAsync"/> ile günceller.
/// </summary>
public sealed class AdvisorService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IIdentityService identity,
    IAccountNotifier notifier)
{
    public async Task<PagedResult<AdvisorListItemDto>> ListAsync(AdvisorListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var advisors = db.Advisors.AsNoTracking().Where(a => a.DeletedAt == null);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = LikePattern.Contains(SearchText.Fold(query.Search));
            advisors = advisors.Where(a => EF.Functions.Like(a.SearchText, pattern, LikePattern.EscapeCharacter));
        }

        if (query.FacultyId is { } facultyId)
        {
            advisors = advisors.Where(a => a.Department!.FacultyId == facultyId);
        }

        if (query.DepartmentId is { } departmentId)
        {
            advisors = advisors.Where(a => a.DepartmentId == departmentId);
        }

        var page = await advisors
            .OrderBy(a => a.LastName).ThenBy(a => a.FirstName).ThenBy(a => a.Id)
            .Select(a => new AdvisorRow(
                a.Id,
                a.UserId,
                a.Title,
                a.FirstName,
                a.LastName,
                a.Email,
                new DepartmentRef(a.DepartmentId, a.Department!.Name, a.Department.Code, a.Department.FacultyId, a.Department.Faculty!.Name),
                db.AdvisorAssignments.Count(x => x.AdvisorId == a.Id && x.EndedAt == null)))
            .ToPagedResultAsync(query, cancellationToken);

        var accounts = await identity.FindManyAsync([.. page.Items.Select(r => r.UserId)], cancellationToken);
        return page.Map(r => new AdvisorListItemDto(
            r.Id,
            $"{r.Title.ToDisplayName()} {r.FirstName} {r.LastName}",
            r.Title,
            r.FirstName,
            r.LastName,
            r.Email,
            r.Department,
            r.ActiveStudentCount,
            accounts.TryGetValue(r.UserId, out var account) && account.IsActive));
    }

    public async Task<Result<AdvisorDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var advisor = await db.Advisors.AsNoTracking()
            .Include(a => a.Department!).ThenInclude(d => d.Faculty)
            .SingleOrDefaultAsync(a => a.Id == id && a.DeletedAt == null, cancellationToken);
        if (advisor is null)
        {
            return AdvisorErrors.NotFound;
        }

        var activeStudents = await db.AdvisorAssignments.CountAsync(a => a.AdvisorId == id && a.EndedAt == null, cancellationToken);
        var account = await identity.FindAsync(advisor.UserId, cancellationToken);
        return ToDetail(advisor, activeStudents, account?.IsActive ?? false);
    }

    public async Task<Result<AdvisorDetailDto>> CreateAsync(CreateAdvisorRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = request.Email.Trim();
        if (await identity.EmailExistsAsync(email, cancellationToken))
        {
            return AdvisorErrors.DuplicateEmail;
        }

        if (!await db.IsDepartmentOpenAsync(request.DepartmentId, cancellationToken))
        {
            return OrganizationErrors.DepartmentUnavailable("departmentId");
        }

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);

        var firstName = Text.Clean(request.FirstName);
        var lastName = Text.Clean(request.LastName);
        var account = await identity.CreateUserAsync(
            new NewUserAccount(email, $"{request.Title.ToDisplayName()} {firstName} {lastName}", Roles.Advisor, Password: null, EmailConfirmed: false),
            cancellationToken);
        if (!account.IsSuccess)
        {
            return account.Error!;
        }

        var advisor = new Advisor(account.Value, email, request.Title, firstName, lastName, request.DepartmentId);
        advisor.UpdateContactInfo(PhoneNumber.NormalizeOptional(request.OfficePhone), request.OfficeLocation, request.OfficeHours);
        db.Advisors.Add(advisor);

        // Danışman şifresini davet e-postasındaki bağlantıyla belirler
        await notifier.QueueInvitationAsync(account.Value, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await GetAsync(advisor.Id, cancellationToken);
    }

    public async Task<Result<AdvisorDetailDto>> UpdateAsync(Guid id, UpdateAdvisorRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var advisor = await db.Advisors.SingleOrDefaultAsync(a => a.Id == id && a.DeletedAt == null, cancellationToken);
        if (advisor is null)
        {
            return AdvisorErrors.NotFound;
        }

        if (advisor.Version != request.Version)
        {
            return AdvisorErrors.VersionConflict;
        }

        if (request.DepartmentId != advisor.DepartmentId && !await db.IsDepartmentOpenAsync(request.DepartmentId, cancellationToken))
        {
            return OrganizationErrors.DepartmentUnavailable("departmentId");
        }

        advisor.UpdateProfile(request.Title, Text.Clean(request.FirstName), Text.Clean(request.LastName), request.DepartmentId);
        advisor.UpdateContactInfo(PhoneNumber.NormalizeOptional(request.OfficePhone), request.OfficeLocation, request.OfficeHours);
        await identity.SetFullNameAsync(advisor.UserId, advisor.FullName, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<AdvisorDetailDto>> GetMineAsync(CancellationToken cancellationToken)
    {
        var advisorId = await GetMyAdvisorIdAsync(cancellationToken);
        return advisorId is null ? AdvisorErrors.ProfileNotFound : await GetAsync(advisorId.Value, cancellationToken);
    }

    public async Task<Result<AdvisorDetailDto>> UpdateMineAsync(UpdateMyAdvisorProfileRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = currentUser.RequiredUserId;
        var advisor = await db.Advisors.SingleOrDefaultAsync(a => a.UserId == userId && a.DeletedAt == null, cancellationToken);
        if (advisor is null)
        {
            return AdvisorErrors.ProfileNotFound;
        }

        if (advisor.Version != request.Version)
        {
            return AdvisorErrors.VersionConflict;
        }

        advisor.UpdateContactInfo(PhoneNumber.NormalizeOptional(request.OfficePhone), request.OfficeLocation, request.OfficeHours);
        await db.SaveChangesAsync(cancellationToken);

        return await GetAsync(advisor.Id, cancellationToken);
    }

    private async Task<Guid?> GetMyAdvisorIdAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequiredUserId;
        var ids = await db.Advisors.Where(a => a.UserId == userId && a.DeletedAt == null).Select(a => a.Id).Take(1).ToListAsync(cancellationToken);
        return ids.Count == 0 ? null : ids[0];
    }

    private static AdvisorDetailDto ToDetail(Advisor advisor, int activeStudents, bool isActive)
    {
        var department = advisor.Department!;
        return new AdvisorDetailDto(
            advisor.Id,
            advisor.UserId,
            advisor.FullName,
            advisor.Title,
            advisor.FirstName,
            advisor.LastName,
            advisor.Email,
            new DepartmentRef(department.Id, department.Name, department.Code, department.FacultyId, department.Faculty!.Name),
            advisor.OfficePhone,
            advisor.OfficeLocation,
            advisor.OfficeHours,
            activeStudents,
            isActive,
            advisor.Version);
    }

    private sealed record AdvisorRow(
        Guid Id,
        Guid UserId,
        AcademicTitle Title,
        string FirstName,
        string LastName,
        string Email,
        DepartmentRef Department,
        int ActiveStudentCount);
}
