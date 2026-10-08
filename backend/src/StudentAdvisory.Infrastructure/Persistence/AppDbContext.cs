using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Authentication;
using StudentAdvisory.Infrastructure.Identity;
using StudentAdvisory.Infrastructure.Security;

namespace StudentAdvisory.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, IFieldEncryptor fieldEncryptor)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Advisor> Advisors => Set<Advisor>();
    public DbSet<AdvisorAssignment> AdvisorAssignments => Set<AdvisorAssignment>();
    public DbSet<AdvisorNote> AdvisorNotes => Set<AdvisorNote>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Identity tablolarına sade adlar ver (AspNetUsers yerine Users gibi)
        builder.Entity<ApplicationUser>().ToTable("Users");
        builder.Entity<IdentityRole<Guid>>().ToTable("Roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("RoleClaims");

        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Hassas alanlar veritabanına şifreli yazılır, okunurken otomatik çözülür
        ValueConverter encrypted = new EncryptedStringConverter(fieldEncryptor);
        builder.Entity<Student>().Property(s => s.NationalId).HasConversion(encrypted);
        builder.Entity<AdvisorNote>().Property(n => n.Content).HasConversion(encrypted);
    }
}
