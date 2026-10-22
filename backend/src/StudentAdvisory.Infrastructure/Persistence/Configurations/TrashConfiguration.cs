using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Infrastructure.Identity;

namespace StudentAdvisory.Infrastructure.Persistence.Configurations;

internal static class TrashConfiguration
{
    /// <summary>Çöp kutusu alanları: silen kullanıcıya bağlantı ve "silinmiş kayıtta gerekçe zorunlu" kuralı.</summary>
    public static void ConfigureTrash<T>(this EntityTypeBuilder<T> builder, string tableName)
        where T : TrashableEntity
    {
        builder.Property(e => e.DeletionReason).HasMaxLength(TrashableEntity.MaxDeletionReasonLength);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(e => e.DeletedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => e.DeletedAt);
        builder.Ignore(e => e.IsDeleted);
        builder.ToTable(t => t.HasCheckConstraint(
            $"CK_{tableName}_Trash",
            "(\"DeletedAt\" IS NULL AND \"DeletedByUserId\" IS NULL AND \"DeletionReason\" IS NULL AND \"AccountWasActive\" IS NULL)"
            + " OR (\"DeletedAt\" IS NOT NULL AND \"DeletionReason\" IS NOT NULL AND \"AccountWasActive\" IS NOT NULL)"));
    }
}
