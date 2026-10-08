using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using StudentAdvisory.Infrastructure.Persistence;

namespace StudentAdvisory.Infrastructure.Authentication;

/// <summary>
/// Her istekte access token'ın hâlâ geçerli bir oturuma ait olduğunu doğrular: hesap aktif mi ve token'daki
/// oturum damgası kullanıcının güncel güvenlik damgasıyla eşleşiyor mu? Böylece hesap pasifleştirildiğinde veya
/// şifre değiştiğinde açık oturumlar 15 dakikalık token süresini beklemeden kapanır.
/// Veritabanı yükünü azaltmak için sonuç kısa süre önbellekte tutulur ve değişiklikte önbellekten silinir.
/// </summary>
public sealed class SessionValidator(AppDbContext db, IMemoryCache cache)
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);

    public async Task<bool> IsValidAsync(Guid userId, string? sessionStamp, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(sessionStamp))
        {
            return false;
        }

        var state = await cache.GetOrCreateAsync(CacheKey(userId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            return await db.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new SessionState(u.IsActive, u.SecurityStamp))
                .SingleOrDefaultAsync(cancellationToken);
        });

        return state is { IsActive: true } && string.Equals(Compute(state.SecurityStamp), sessionStamp, StringComparison.Ordinal);
    }

    /// <summary>Kullanıcının hesap durumu değiştiğinde çağrılır.</summary>
    public void Invalidate(Guid userId) => cache.Remove(CacheKey(userId));

    /// <summary>Güvenlik damgasının kısa özeti (damganın kendisi token'a yazılmaz).</summary>
    public static string Compute(string? securityStamp) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(securityStamp ?? string.Empty)))[..16];

    private static string CacheKey(Guid userId) => $"session:{userId}";

    private sealed record SessionState(bool IsActive, string? SecurityStamp);
}
