using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Infrastructure.Persistence;

/// <summary>Öğrencinin TC kimlik no'su eklendiğinde veya değiştiğinde arama özetini (NationalIdHash) günceller.</summary>
public sealed class NationalIdIndexInterceptor(INationalIdIndex nationalIdIndex) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        UpdateHashes(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        UpdateHashes(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void UpdateHashes(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries<Student>())
        {
            var nationalId = entry.Property(s => s.NationalId);
            if (entry.State == EntityState.Added || (entry.State == EntityState.Modified && nationalId.IsModified))
            {
                entry.Property(s => s.NationalIdHash).CurrentValue = nationalIdIndex.Compute(nationalId.CurrentValue);
            }
        }
    }
}
