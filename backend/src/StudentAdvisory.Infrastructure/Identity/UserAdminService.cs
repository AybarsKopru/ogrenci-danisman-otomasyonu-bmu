using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Users;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Infrastructure.Authentication;
using StudentAdvisory.Infrastructure.Persistence;

namespace StudentAdvisory.Infrastructure.Identity;

public sealed class UserAdminService(
    UserManager<ApplicationUser> userManager,
    AppDbContext db,
    ICurrentUser currentUser,
    IIdentityService identity,
    IAccountNotifier notifier,
    SessionValidator sessions,
    TimeProvider timeProvider) : IUserAdminService
{
    public async Task<PagedResult<UserListItemDto>> ListAsync(UserListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var users = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = LikePattern.Contains(query.Search.Trim());
            users = users.Where(u =>
                EF.Functions.ILike(u.FullName, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(u.Email!, pattern, LikePattern.EscapeCharacter));
        }

        if (query.Role is not null)
        {
            var roleName = query.Role;
            users = users.Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == roleName)));
        }

        if (query.IsActive is { } isActive)
        {
            users = users.Where(u => u.IsActive == isActive);
        }

        var page = await users
            .OrderBy(u => u.FullName).ThenBy(u => u.Id)
            .Select(u => new UserRow(u.Id, u.Email!, u.FullName, u.IsActive, u.EmailConfirmed, u.CreatedAt, u.LastLoginAt))
            .ToPagedResultAsync(query, cancellationToken);

        var ids = page.Items.Select(u => u.Id).ToList();
        var roles = await db.UserRoles.AsNoTracking()
            .Where(ur => ids.Contains(ur.UserId))
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
            .ToListAsync(cancellationToken);
        var rolesByUser = roles.ToLookup(r => r.UserId, r => r.Name!);

        return page.Map(u => new UserListItemDto(
            u.Id, u.Email, u.FullName, [.. rolesByUser[u.Id].Order()], u.IsActive, u.EmailConfirmed, u.CreatedAt, u.LastLoginAt));
    }

    public async Task<Result<UserListItemDto>> CreateStaffAsync(CreateStaffUserRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = request.Email.Trim();
        if (await identity.EmailExistsAsync(email, cancellationToken))
        {
            return UserErrors.DuplicateEmail;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var created = await identity.CreateUserAsync(
            new NewUserAccount(email, Text.Clean(request.FullName), request.Role, Password: null, EmailConfirmed: false),
            cancellationToken);
        if (!created.IsSuccess)
        {
            return created.Error!;
        }

        await notifier.QueueInvitationAsync(created.Value, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == created.Value, cancellationToken);
        return new UserListItemDto(user.Id, user.Email!, user.FullName, [request.Role], user.IsActive, user.EmailConfirmed, user.CreatedAt, user.LastLoginAt);
    }

    public async Task<Result> DeactivateAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (userId == currentUser.RequiredUserId)
        {
            return UserErrors.CannotDeactivateSelf;
        }

        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        if (!user.IsActive)
        {
            return Result.Success();
        }

        var roles = await userManager.GetRolesAsync(user);
        if (roles.Contains(Roles.Admin) && !await AnotherActiveAdminExistsAsync(userId, cancellationToken))
        {
            return UserErrors.LastAdmin;
        }

        if (roles.Contains(Roles.Advisor)
            && await db.AdvisorAssignments.AnyAsync(a => a.Advisor!.UserId == userId && a.EndedAt == null, cancellationToken))
        {
            return UserErrors.AdvisorHasStudents;
        }

        await CloseAsync(user, cancellationToken);
        return Result.Success();
    }

    public async Task<Result> ActivateAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        if (user.IsActive)
        {
            return Result.Success();
        }

        if (await db.Students.IgnoreQueryFilters().AnyAsync(s => s.UserId == userId && s.DeletedAt != null, cancellationToken)
            || await db.Advisors.AnyAsync(a => a.UserId == userId && a.DeletedAt != null, cancellationToken))
        {
            return UserErrors.InTrash;
        }

        await OpenAsync(user);
        return Result.Success();
    }

    public async Task<bool> DisableSignInAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new InvalidOperationException($"Kullanıcı bulunamadı: {userId}");
        if (!user.IsActive)
        {
            return false;
        }

        await CloseAsync(user, cancellationToken);
        return true;
    }

    public async Task EnableSignInAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new InvalidOperationException($"Kullanıcı bulunamadı: {userId}");
        if (!user.IsActive)
        {
            await OpenAsync(user);
        }
    }

    private async Task CloseAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        user.IsActive = false;

        // Güvenlik damgası değişince kullanıcının elindeki tüm access token'lar bir sonraki istekte reddedilir
        await userManager.UpdateSecurityStampAsync(user);
        await db.RevokeAllRefreshTokensAsync(user.Id, timeProvider.GetUtcNow(), cancellationToken);
        sessions.Invalidate(user.Id);
    }

    private async Task OpenAsync(ApplicationUser user)
    {
        user.IsActive = true;
        await userManager.UpdateAsync(user);
        sessions.Invalidate(user.Id);
    }

    public async Task<Result> SendPasswordResetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var account = await identity.FindAsync(userId, cancellationToken);
        if (account is null)
        {
            return UserErrors.NotFound;
        }

        if (!account.IsActive)
        {
            return UserErrors.Inactive;
        }

        await notifier.QueuePasswordResetAsync(userId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private async Task<bool> AnotherActiveAdminExistsAsync(Guid excludedUserId, CancellationToken cancellationToken)
    {
        var admins = await userManager.GetUsersInRoleAsync(Roles.Admin);
        return admins.Any(a => a.Id != excludedUserId && a.IsActive);
    }

    private sealed record UserRow(
        Guid Id,
        string Email,
        string FullName,
        bool IsActive,
        bool EmailConfirmed,
        DateTimeOffset CreatedAt,
        DateTimeOffset? LastLoginAt);
}
