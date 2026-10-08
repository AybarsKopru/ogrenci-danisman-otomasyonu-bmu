namespace StudentAdvisory.Infrastructure.Authentication;

/// <summary>
/// Kullanıcıya verilen refresh token. Token'ın kendisi değil, yalnızca SHA-256 özeti saklanır;
/// veritabanı ele geçirilse bile token'lar kullanılamaz.
/// </summary>
public sealed class RefreshToken
{
    private RefreshToken()
    {
    }

    public RefreshToken(Guid userId, string tokenHash, DateTimeOffset createdAt, DateTimeOffset expiresAt)
    {
        Id = Guid.CreateVersion7();
        UserId = userId;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Kullanıldığında (döndürüldüğünde), çıkış yapıldığında veya şifre değiştiğinde doldurulur.</summary>
    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>Bu token yenilenirken yerine verilen token. Doluysa token "kullanılmış" demektir.</summary>
    public Guid? ReplacedByTokenId { get; private set; }
}
