using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Infrastructure.Persistence;

namespace StudentAdvisory.Infrastructure.Identity;

public sealed class IdentityService(UserManager<ApplicationUser> userManager, AppDbContext db, TimeProvider timeProvider) : IIdentityService
{
    public async Task<Result<Guid>> CreateUserAsync(NewUserAccount account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        var user = new ApplicationUser
        {
            UserName = account.Email,
            Email = account.Email,
            EmailConfirmed = account.EmailConfirmed,
            FullName = account.FullName,
        };

        var created = account.Password is null
            ? await userManager.CreateAsync(user)
            : await userManager.CreateAsync(user, account.Password);
        if (!created.Succeeded)
        {
            return ToError(created);
        }

        var roleAdded = await userManager.AddToRoleAsync(user, account.Role);
        if (!roleAdded.Succeeded)
        {
            throw new InvalidOperationException($"Rol atanamadı: {string.Join(" ", roleAdded.Errors.Select(e => e.Description))}");
        }

        return user.Id;
    }

    public async Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken) =>
        await userManager.FindByEmailAsync(email) is not null;

    public Task<UserAccountSummary?> FindAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserAccountSummary(u.Id, u.Email!, u.FullName, u.IsActive, u.EmailConfirmed))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, UserAccountSummary>> FindManyAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, UserAccountSummary>();
        }

        return await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new UserAccountSummary(u.Id, u.Email!, u.FullName, u.IsActive, u.EmailConfirmed))
            .ToDictionaryAsync(u => u.Id, cancellationToken);
    }

    /// <summary>Görünen adı günceller. Değişiklik çağıranın SaveChanges çağrısıyla aynı işlemde kaydedilir.</summary>
    public async Task SetFullNameAsync(Guid userId, string fullName, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleAsync(u => u.Id == userId, cancellationToken);
        user.FullName = fullName;
    }

    public async Task<UserStatistics> GetStatisticsAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var users = db.Users.AsNoTracking();
        var total = await users.CountAsync(cancellationToken);
        var active = await users.CountAsync(u => u.IsActive, cancellationToken);
        var pendingInvitation = await users.CountAsync(u => u.IsActive && u.PasswordHash == null, cancellationToken);
        var lockedOut = await users.CountAsync(u => u.LockoutEnd != null && u.LockoutEnd > now, cancellationToken);
        var byRole = await db.UserRoles.AsNoTracking()
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name!)
            .GroupBy(name => name)
            .Select(g => new { Role = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return new UserStatistics(
            total,
            active,
            total - active,
            pendingInvitation,
            lockedOut,
            Roles.All.ToDictionary(role => role, role => byRole.Where(r => r.Role == role).Sum(r => r.Count)));
    }

    private static Error ToError(IdentityResult result)
    {
        if (result.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            return Error.Conflict("user.duplicate_email", "Bu e-posta adresiyle kayıtlı bir hesap var.");
        }

        var messages = result.Errors.Select(e => e.Description).ToArray();
        var field = result.Errors.All(e => e.Code.StartsWith("Password", StringComparison.Ordinal)) ? "password" : "email";
        return new Error(ErrorType.Validation, "user.invalid", string.Join(" ", messages))
        {
            FieldErrors = new Dictionary<string, string[]> { [field] = messages },
        };
    }
}
