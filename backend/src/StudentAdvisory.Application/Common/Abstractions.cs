using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Common;

/// <summary>İş kurallarının kullandığı veritabanı erişimi. Uygulaması Infrastructure katmanındadır.</summary>
public interface IAppDbContext
{
    DbSet<Faculty> Faculties { get; }
    DbSet<Department> Departments { get; }
    DbSet<Student> Students { get; }
    DbSet<Advisor> Advisors { get; }
    DbSet<AdvisorAssignment> AdvisorAssignments { get; }
    DbSet<AdvisorNote> AdvisorNotes { get; }
    DbSet<StudentImport> StudentImports { get; }
    DbSet<StudentImportRow> StudentImportRows { get; }
    DbSet<AuditLog> AuditLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}

/// <summary>İsteği yapan kullanıcı (token'dan okunur).</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    bool IsInRole(string role);

    Guid RequiredUserId => UserId ?? throw new InvalidOperationException("Giriş yapmış kullanıcı yok.");

    /// <summary>Admin veya Okul Yetkilisi: tüm öğrencileri yönetebilen roller.</summary>
    bool IsStaff => IsInRole(Roles.Admin) || IsInRole(Roles.SchoolOfficial);
}

public sealed record NewUserAccount(string Email, string FullName, string Role, string? Password, bool EmailConfirmed);

public sealed record UserAccountSummary(Guid Id, string Email, string FullName, bool IsActive, bool EmailConfirmed);

/// <summary>Giriş hesapları (ASP.NET Core Identity) üzerindeki işlemler.</summary>
public interface IIdentityService
{
    /// <summary>Hesap açar. Şifre verilmezse kullanıcı şifresini davet e-postasındaki bağlantıyla belirler.</summary>
    Task<Result<Guid>> CreateUserAsync(NewUserAccount account, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken);

    Task<UserAccountSummary?> FindAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, UserAccountSummary>> FindManyAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    Task SetFullNameAsync(Guid userId, string fullName, CancellationToken cancellationToken);

    /// <summary>Admin paneli için hesap istatistikleri.</summary>
    Task<UserStatistics> GetStatisticsAsync(CancellationToken cancellationToken);
}

/// <param name="PendingInvitation">Hesabı açılmış ama davet bağlantısıyla henüz şifresini belirlememiş kullanıcılar.</param>
/// <param name="LockedOut">Hatalı şifre denemeleri nedeniyle şu an kilitli hesaplar.</param>
public sealed record UserStatistics(int Total, int Active, int Inactive, int PendingInvitation, int LockedOut, IReadOnlyDictionary<string, int> ByRole);

/// <summary>
/// Hesapla ilgili e-postaları gönderim kuyruğuna (outbox) ekler. E-postalar çağıranın
/// <see cref="IAppDbContext.SaveChangesAsync"/> çağrısıyla aynı işlemde kaydedilir ve arka planda gönderilir;
/// böylece işlem başarısız olursa e-posta da gitmez, e-posta sunucusu çökerse işlem yine de tamamlanır.
/// </summary>
public interface IAccountNotifier
{
    Task QueueEmailConfirmationAsync(Guid userId, CancellationToken cancellationToken);

    Task QueueInvitationAsync(Guid userId, CancellationToken cancellationToken);

    Task QueuePasswordResetAsync(Guid userId, CancellationToken cancellationToken);

    void QueueRegistrationApproved(string email, string fullName);

    void QueueRegistrationRejected(string email, string fullName, string reason);

    void QueueAdvisorAssigned(string studentEmail, string studentName, string advisorName);
}

/// <summary>TC kimlik no için anahtarlı özet (blind index): şifreli veriyi çözmeden eşitlik araması sağlar.</summary>
public interface INationalIdIndex
{
    string Compute(string nationalId);
}
