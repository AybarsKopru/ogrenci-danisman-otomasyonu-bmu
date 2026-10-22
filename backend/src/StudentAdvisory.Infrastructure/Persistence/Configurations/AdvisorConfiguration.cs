using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Identity;

namespace StudentAdvisory.Infrastructure.Persistence.Configurations;

public sealed class AdvisorConfiguration : IEntityTypeConfiguration<Advisor>
{
    public void Configure(EntityTypeBuilder<Advisor> builder)
    {
        builder.Property(a => a.Email).HasMaxLength(256).IsRequired();
        builder.Property(a => a.FirstName).HasMaxLength(100).IsRequired().UseCollation(AppDbContext.TurkishCollation);
        builder.Property(a => a.LastName).HasMaxLength(100).IsRequired().UseCollation(AppDbContext.TurkishCollation);
        builder.Property(a => a.OfficePhone).HasMaxLength(20);
        builder.Property(a => a.OfficeLocation).HasMaxLength(100);
        builder.Property(a => a.OfficeHours).HasMaxLength(500);
        builder.Property(a => a.SearchText).HasMaxLength(500).IsRequired();
        builder.Property(a => a.Version).IsRowVersion();

        builder.HasOne(a => a.Department).WithMany().HasForeignKey(a => a.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithOne().HasForeignKey<Advisor>(a => a.UserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.Email).IsUnique();
        builder.HasIndex(a => a.SearchText).HasMethod("gin").HasOperators("gin_trgm_ops");

        builder.Ignore(a => a.FullName);

        // Danışmanda genel sorgu filtresi yok: atama geçmişi ve notlar silinmiş danışmana bağlı kalmalı
        // (filtre bu satırları sessizce gizlerdi). Listeler ve atama kontrolleri DeletedAt'ı açıkça filtreler.
        builder.ConfigureTrash("Advisors");
    }
}
