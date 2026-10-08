using System.Security.Claims;
using StudentAdvisory.Application.Auth;

namespace StudentAdvisory.Api.Security;

public static class ClaimsPrincipalExtensions
{
    /// <summary>Token'daki kullanıcı kimliği. Yalnızca [Authorize] ile korunan uç noktalarda kullanılır.</summary>
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        var value = principal.FindFirstValue(AppClaimTypes.Subject);
        return Guid.TryParse(value, out var userId)
            ? userId
            : throw new InvalidOperationException("Token'da geçerli bir kullanıcı kimliği yok.");
    }
}
