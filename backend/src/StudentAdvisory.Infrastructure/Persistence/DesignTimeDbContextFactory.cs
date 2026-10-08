using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using StudentAdvisory.Infrastructure.Auditing;
using StudentAdvisory.Infrastructure.Security;

namespace StudentAdvisory.Infrastructure.Persistence;

/// <summary>
/// Yalnızca "dotnet ef migrations add" komutu için. Migration üretirken veritabanına bağlanılmaz,
/// gerçek şifreleme anahtarı da gerekmez (şema anahtardan bağımsızdır).
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=design_time")
            .Options;

        return new AppDbContext(
            options,
            new AesGcmFieldEncryptor(RandomNumberGenerator.GetBytes(AesGcmFieldEncryptor.KeySize)),
            new NoAuditContext());
    }
}
