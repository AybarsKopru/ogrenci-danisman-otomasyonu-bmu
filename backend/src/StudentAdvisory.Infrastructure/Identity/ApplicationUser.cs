using Microsoft.AspNetCore.Identity;
using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Infrastructure.Identity;

/// <summary>Giriş hesabı. Öğrenci ve danışman kayıtları bu hesaba UserId ile bağlanır.</summary>
public sealed class ApplicationUser : IdentityUser<Guid>, IHasTimestamps
{
    public ApplicationUser()
    {
        Id = Guid.CreateVersion7();
    }

    /// <summary>Arayüzde ve kayıtlarda gösterilen ad.</summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>Kullanıcı ilk girişte şifresini değiştirmek zorunda mı (yalnızca ilk Admin hesabı için kullanılır).</summary>
    public bool MustChangePassword { get; set; }

    /// <summary>Pasif hesaplar giriş yapamaz ve açık oturumları anında geçersiz olur. Hesaplar silinmez, pasifleştirilir.</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset? LastLoginAt { get; set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
}
