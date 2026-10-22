using FluentValidation;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Application.Users;

public sealed record UserListQuery : IPagedQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;

    /// <summary>Ad soyad veya e-postada arar.</summary>
    public string? Search { get; init; }

    public string? Role { get; init; }
    public bool? IsActive { get; init; }
}

public sealed record UserListItemDto(
    Guid Id,
    string Email,
    string FullName,
    IReadOnlyList<string> Roles,
    bool IsActive,
    bool EmailConfirmed,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt);

/// <summary>
/// Admin veya Okul Yetkilisi hesabı açma. Danışman hesapları danışman kaydıyla, öğrenci hesapları öğrenci kaydıyla açılır.
/// </summary>
public sealed record CreateStaffUserRequest(string Email, string FullName, string Role);

/// <summary>Kullanıcı yönetimi (yalnızca Admin). Uygulaması Identity'ye bağlı olduğu için Infrastructure katmanındadır.</summary>
public interface IUserAdminService
{
    Task<PagedResult<UserListItemDto>> ListAsync(UserListQuery query, CancellationToken cancellationToken);

    Task<Result<UserListItemDto>> CreateStaffAsync(CreateStaffUserRequest request, CancellationToken cancellationToken);

    /// <summary>Hesabı pasifleştirir: tüm oturumları anında kapanır, giriş yapamaz. Kayıtları silinmez.</summary>
    Task<Result> DeactivateAsync(Guid userId, CancellationToken cancellationToken);

    Task<Result> ActivateAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Kayıt çöp kutusuna taşınırken hesabı kapatır (oturumlar anında düşer). Hesabın önceden aktif olup olmadığını döner.
    /// Değişiklik çağıranın işlemine dahildir.
    /// </summary>
    Task<bool> DisableSignInAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Kayıt çöp kutusundan geri alınınca hesabı yeniden açar.</summary>
    Task EnableSignInAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Kullanıcıya şifre sıfırlama bağlantısı gönderir (Admin şifreyi hiçbir zaman görmez).</summary>
    Task<Result> SendPasswordResetAsync(Guid userId, CancellationToken cancellationToken);
}

public static class UserErrors
{
    public static readonly Error NotFound = Error.NotFound("user.not_found", "Kullanıcı bulunamadı.");

    public static readonly Error DuplicateEmail = Error.Conflict("user.duplicate_email", "Bu e-posta adresiyle kayıtlı bir hesap var.");

    public static readonly Error CannotDeactivateSelf = Error.Conflict("user.cannot_deactivate_self", "Kendi hesabınızı pasifleştiremezsiniz.");

    public static readonly Error LastAdmin = Error.Conflict("user.last_admin", "Sistemdeki son aktif Admin hesabı pasifleştirilemez.");

    public static readonly Error AdvisorHasStudents = Error.Conflict(
        "user.advisor_has_students",
        "Bu danışmanın aktif öğrencileri var. Hesabı pasifleştirmeden önce öğrencilerini başka bir danışmana aktarın.");

    public static readonly Error Inactive = Error.Conflict("user.inactive", "Hesap pasif durumda.");

    public static readonly Error InTrash = Error.Conflict(
        "user.in_trash",
        "Bu hesabın öğrenci/danışman kaydı çöp kutusunda. Hesabı açmak için kaydı çöp kutusundan geri alın.");
}

public sealed class CreateStaffUserRequestValidator : AbstractValidator<CreateStaffUserRequest>
{
    public static readonly IReadOnlyList<string> AllowedRoles = [Roles.Admin, Roles.SchoolOfficial];

    public CreateStaffUserRequestValidator()
    {
        RuleFor(x => x.Email).Email().WithName("E-posta");
        RuleFor(x => x.FullName).PersonName(200).WithName("Ad soyad");
        RuleFor(x => x.Role)
            .NotEmpty()
            .Must(role => AllowedRoles.Contains(role))
            .WithMessage($"Rol şunlardan biri olmalı: {string.Join(", ", AllowedRoles)}. Danışman ve öğrenci hesapları kendi ekranlarından açılır.")
            .WithName("Rol");
    }
}

public sealed class UserListQueryValidator : AbstractValidator<UserListQuery>
{
    public UserListQueryValidator()
    {
        this.AddPagingRules();
        RuleFor(x => x.Search).MaximumLength(100).WithName("Arama");
        RuleFor(x => x.Role)
            .Must(role => role is null || Roles.All.Contains(role))
            .WithMessage($"Rol şunlardan biri olmalı: {string.Join(", ", Roles.All)}.")
            .WithName("Rol");
    }
}
