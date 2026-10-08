using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Organization;

/// <summary>Fakülte ve bölüm tanımları (Admin yönetir, herkes okuyabilir).</summary>
public sealed class OrganizationService(IAppDbContext db)
{
    public async Task<IReadOnlyList<FacultyDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken)
    {
        var faculties = await db.Faculties.AsNoTracking()
            .Where(f => includeInactive || f.IsActive)
            .OrderBy(f => f.Name)
            .Select(f => new { f.Id, f.Name, f.IsActive })
            .ToListAsync(cancellationToken);

        var departments = await db.Departments.AsNoTracking()
            .Where(d => includeInactive || d.IsActive)
            .OrderBy(d => d.Name)
            .Select(d => new { d.FacultyId, Dto = new DepartmentDto(d.Id, d.Name, d.Code, d.IsActive) })
            .ToListAsync(cancellationToken);

        var byFaculty = departments.ToLookup(d => d.FacultyId, d => d.Dto);
        return [.. faculties.Select(f => new FacultyDto(f.Id, f.Name, f.IsActive, [.. byFaculty[f.Id]]))];
    }

    public async Task<Result<FacultyDto>> CreateFacultyAsync(CreateFacultyRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = Text.Clean(request.Name);
        if (await db.Faculties.AnyAsync(f => f.Name == name, cancellationToken))
        {
            return OrganizationErrors.DuplicateFacultyName;
        }

        var faculty = new Faculty(name);
        db.Faculties.Add(faculty);
        await db.SaveChangesAsync(cancellationToken);
        return new FacultyDto(faculty.Id, faculty.Name, faculty.IsActive, []);
    }

    public async Task<Result> UpdateFacultyAsync(Guid id, UpdateFacultyRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var faculty = await db.Faculties.SingleOrDefaultAsync(f => f.Id == id, cancellationToken);
        if (faculty is null)
        {
            return OrganizationErrors.FacultyNotFound;
        }

        var name = Text.Clean(request.Name);
        if (await db.Faculties.AnyAsync(f => f.Name == name && f.Id != id, cancellationToken))
        {
            return OrganizationErrors.DuplicateFacultyName;
        }

        faculty.Rename(name);
        faculty.SetActive(request.IsActive);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<DepartmentDto>> CreateDepartmentAsync(CreateDepartmentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await db.Faculties.AnyAsync(f => f.Id == request.FacultyId, cancellationToken))
        {
            return Error.Validation("faculty.not_found", "facultyId", "Fakülte bulunamadı.");
        }

        var name = Text.Clean(request.Name);
        var code = request.Code.Trim().ToUpperInvariant();
        var conflict = await FindDepartmentConflictAsync(request.FacultyId, name, code, excludeId: null, cancellationToken);
        if (conflict is not null)
        {
            return conflict;
        }

        var department = new Department(request.FacultyId, name, code);
        db.Departments.Add(department);
        await db.SaveChangesAsync(cancellationToken);
        return new DepartmentDto(department.Id, department.Name, department.Code, department.IsActive);
    }

    public async Task<Result> UpdateDepartmentAsync(Guid id, UpdateDepartmentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var department = await db.Departments.SingleOrDefaultAsync(d => d.Id == id, cancellationToken);
        if (department is null)
        {
            return OrganizationErrors.DepartmentNotFound;
        }

        var name = Text.Clean(request.Name);
        var code = request.Code.Trim().ToUpperInvariant();
        var conflict = await FindDepartmentConflictAsync(department.FacultyId, name, code, id, cancellationToken);
        if (conflict is not null)
        {
            return conflict;
        }

        department.Update(name, code);
        department.SetActive(request.IsActive);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private async Task<Error?> FindDepartmentConflictAsync(Guid facultyId, string name, string code, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (await db.Departments.AnyAsync(d => d.Code == code && d.Id != excludeId, cancellationToken))
        {
            return OrganizationErrors.DuplicateDepartmentCode;
        }

        if (await db.Departments.AnyAsync(d => d.FacultyId == facultyId && d.Name == name && d.Id != excludeId, cancellationToken))
        {
            return OrganizationErrors.DuplicateDepartmentName;
        }

        return null;
    }
}
