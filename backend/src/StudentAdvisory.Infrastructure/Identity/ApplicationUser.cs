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

    /// <summary>Hesap Admin/Yetkili tarafından açıldıysa kullanıcı ilk girişte şifresini değiştirmek zorundadır.</summary>
    public bool MustChangePassword { get; set; }

    /// <summary>Pasif hesaplar giriş yapamaz. Hesaplar silinmez, pasifleştirilir.</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
}
