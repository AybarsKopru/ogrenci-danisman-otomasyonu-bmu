namespace StudentAdvisory.Domain.Common;

/// <summary>
/// Admin'in silebildiği kayıtlar (öğrenci, danışman). Silme kalıcı değildir: kayıt "çöp kutusuna" taşınır,
/// ekranlardan kalkar ve giriş hesabı kapanır; Admin isterse geri alır. Kim, ne zaman, neden sildi saklanır.
/// </summary>
public abstract class TrashableEntity : Entity
{
    public const int MaxDeletionReasonLength = 500;

    /// <summary>Çöp kutusuna taşınma zamanı (boşsa kayıt kullanımda).</summary>
    public DateTimeOffset? DeletedAt { get; private set; }

    public Guid? DeletedByUserId { get; private set; }

    public string? DeletionReason { get; private set; }

    /// <summary>Giriş hesabı silinmeden önce aktif miydi? Geri alınınca hesap bu duruma döner.</summary>
    public bool? AccountWasActive { get; private set; }

    public bool IsDeleted => DeletedAt is not null;

    public void MoveToTrash(Guid deletedByUserId, string reason, bool accountWasActive, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (IsDeleted)
        {
            throw new DomainRuleException("trash.already_deleted", "Kayıt zaten çöp kutusunda.");
        }

        DeletedAt = now;
        DeletedByUserId = deletedByUserId;
        DeletionReason = reason.Trim();
        AccountWasActive = accountWasActive;
    }

    /// <summary>Kaydı çöp kutusundan çıkarır; giriş hesabının yeniden açılıp açılmayacağını döner.</summary>
    public bool Restore()
    {
        if (!IsDeleted)
        {
            throw new DomainRuleException("trash.not_deleted", "Kayıt çöp kutusunda değil.");
        }

        var reactivateAccount = AccountWasActive ?? false;
        DeletedAt = null;
        DeletedByUserId = null;
        DeletionReason = null;
        AccountWasActive = null;
        return reactivateAccount;
    }
}
