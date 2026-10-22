using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Authentication;
using StudentAdvisory.Infrastructure.Email;
using StudentAdvisory.Infrastructure.Identity;
using StudentAdvisory.Infrastructure.Security;

namespace StudentAdvisory.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, IFieldEncryptor fieldEncryptor, IAuditContext auditContext)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options), IAppDbContext, IDataProtectionKeyContext
{
    /// <summary>Türkçe sıralama kuralının (ICU) veritabanındaki adı.</summary>
    public const string TurkishCollation = "turkish";

    public DbSet<Faculty> Faculties => Set<Faculty>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<StudentGuardian> StudentGuardians => Set<StudentGuardian>();
    public DbSet<Advisor> Advisors => Set<Advisor>();
    public DbSet<AdvisorAssignment> AdvisorAssignments => Set<AdvisorAssignment>();
    public DbSet<AdvisorNote> AdvisorNotes => Set<AdvisorNote>();
    public DbSet<StudentImport> StudentImports => Set<StudentImport>();
    public DbSet<StudentImportRow> StudentImportRows => Set<StudentImportRow>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<OutboxEmail> OutboxEmails => Set<OutboxEmail>();

    /// <summary>ASP.NET Core Data Protection anahtarları (şifre sıfırlama/davet bağlantıları yeniden başlatmada geçerli kalsın diye).</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <summary>Otomatik log kayıtlarında kullanılan bağlam (işlemi yapan kullanıcı, IP).</summary>
    internal IAuditContext AuditContext => auditContext;

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        Database.BeginTransactionAsync(cancellationToken);

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);

        // Öğrencideki çöp kutusu filtresi; veli, atama ve notlar için EF "zorunlu ilişkide filtre" uyarısı verir.
        // Bilinçli: silinen öğrencinin alt kayıtları yalnızca öğrenci üzerinden okunur, aktif ataması silmede kapatılır.
        optionsBuilder.ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // Enum'lar veritabanında okunabilir metin olarak saklanır ("Approved" gibi), sayı olarak değil
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(40);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Türkçe karakterli arama için trigram indeksi (LIKE '%...%' sorgularını hızlandırır)
        builder.HasPostgresExtension("pg_trgm");

        // Türk alfabesine göre sıralama (C, Ç, ... I, İ, ... S, Ş): isim sütunlarında kullanılır
        builder.HasCollation(TurkishCollation, locale: "tr-TR", provider: "icu", deterministic: true);

        // Identity tablolarına sade adlar ver (AspNetUsers yerine Users gibi)
        builder.Entity<ApplicationUser>().ToTable("Users");
        builder.Entity<IdentityRole<Guid>>().ToTable("Roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("RoleClaims");

        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Id'ler her zaman uygulamada (Guid v7) üretilir. EF'ye bunu söylemezsek, mevcut bir kayda eklenen yeni
        // alt kayıtları (ör. veliler) Id'leri dolu olduğu için "var olan kayıt" sanıp güncellemeye çalışır.
        foreach (var entityType in builder.Model.GetEntityTypes().Where(t => typeof(Entity).IsAssignableFrom(t.ClrType)))
        {
            builder.Entity(entityType.ClrType).Property(nameof(Entity.Id)).ValueGeneratedNever();
        }

        // Hassas alanlar veritabanına şifreli yazılır, okunurken otomatik çözülür
        ValueConverter encrypted = new EncryptedStringConverter(fieldEncryptor);
        builder.Entity<Student>().Property(s => s.NationalId).HasConversion(encrypted);
        builder.Entity<AdvisorNote>().Property(n => n.Subject).HasConversion(encrypted);
        builder.Entity<AdvisorNote>().Property(n => n.Content).HasConversion(encrypted);
        builder.Entity<StudentImportRow>().Property(r => r.Payload).HasConversion(encrypted);
        builder.Entity<OutboxEmail>().Property(e => e.HtmlBody).HasConversion(encrypted);
        builder.Entity<OutboxEmail>().Property(e => e.TextBody).HasConversion(encrypted);
    }
}
