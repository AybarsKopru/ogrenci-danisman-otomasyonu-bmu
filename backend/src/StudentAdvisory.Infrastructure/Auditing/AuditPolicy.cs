using Microsoft.AspNetCore.Identity;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Identity;

namespace StudentAdvisory.Infrastructure.Auditing;

/// <summary>
/// Hangi tabloların otomatik loglanacağı ve hangi alanların log'a nasıl yazılacağı.
/// Kural: log'u okuyan Admin de olsa şifreli/gizli verinin kendisini göremez.
/// </summary>
internal static class AuditPolicy
{
    public const string Hidden = "[gizli]";
    public const string PasswordSet = "[ayarlandı]";

    private static readonly HashSet<Type> AuditedTypes =
    [
        typeof(Faculty),
        typeof(Department),
        typeof(Student),
        typeof(StudentGuardian),
        typeof(Advisor),
        typeof(AdvisorAssignment),
        typeof(AdvisorNote),
        typeof(StudentImport),
        typeof(ApplicationUser),
        typeof(IdentityUserRole<Guid>),
    ];

    /// <summary>Türetilmiş, teknik veya ayrıca olay olarak loglanan alanlar: log'a hiç yazılmaz.</summary>
    private static readonly HashSet<string> IgnoredProperties = new(StringComparer.Ordinal)
    {
        nameof(Student.SearchText),
        nameof(Student.NationalIdHash),
        nameof(Student.Version),
        nameof(IHasTimestamps.CreatedAt),
        nameof(IHasTimestamps.UpdatedAt),
        nameof(ApplicationUser.ConcurrencyStamp),
        nameof(ApplicationUser.SecurityStamp),
        nameof(ApplicationUser.NormalizedEmail),
        nameof(ApplicationUser.NormalizedUserName),
        nameof(ApplicationUser.UserName),
        nameof(ApplicationUser.AccessFailedCount), // başarısız girişler ayrı güvenlik olayı olarak loglanır
        nameof(ApplicationUser.LastLoginAt), // girişler ayrı güvenlik olayı olarak loglanır
        nameof(ApplicationUser.LockoutEnd), // kilitlenme ayrı güvenlik olayı olarak loglanır
        nameof(ApplicationUser.LockoutEnabled),
        nameof(ApplicationUser.PhoneNumber),
        nameof(ApplicationUser.PhoneNumberConfirmed),
        nameof(ApplicationUser.TwoFactorEnabled),
        nameof(StudentImport.ProcessedRows), // aktarım sırasında her satırda değişir
        nameof(TrashableEntity.AccountWasActive), // teknik: geri alınca hesabın açılıp açılmayacağı (hesap değişikliği ayrıca loglanır)
    };

    public static bool IsAudited(Type type) => AuditedTypes.Contains(type);

    public static bool IsIgnored(string propertyName) => IgnoredProperties.Contains(propertyName);

    /// <summary>Değeri log'a yazılmadan önce maskelenir veya gizlenir.</summary>
    public static object? Redact(Type entityType, string propertyName, object? value) => (entityType.Name, propertyName) switch
    {
        (nameof(Student), nameof(Student.NationalId)) => value is string nationalId ? TurkishNationalId.Mask(nationalId) : null,
        (nameof(AdvisorNote), nameof(AdvisorNote.Subject) or nameof(AdvisorNote.Content)) => value is null ? null : Hidden,
        (nameof(ApplicationUser), nameof(ApplicationUser.PasswordHash)) => value is null ? null : PasswordSet,
        _ => value,
    };
}
