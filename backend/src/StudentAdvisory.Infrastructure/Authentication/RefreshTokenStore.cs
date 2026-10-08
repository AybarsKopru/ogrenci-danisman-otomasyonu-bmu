using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Infrastructure.Persistence;

namespace StudentAdvisory.Infrastructure.Authentication;

internal static class RefreshTokenStore
{
    /// <summary>Kullanıcının tüm aktif refresh token'larını iptal eder (tüm cihazlardaki oturumlar kapanır).</summary>
    public static Task<int> RevokeAllRefreshTokensAsync(this AppDbContext db, Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
}
