using System.Security.Claims;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Api.Http;

/// <summary>İsteği yapan kullanıcıyı doğrulanmış access token'dan okur.</summary>
public sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public Guid? UserId =>
        Principal?.Identity?.IsAuthenticated == true && Guid.TryParse(Principal.FindFirstValue(AppClaimTypes.Subject), out var id)
            ? id
            : null;

    public bool IsInRole(string role) => Principal?.IsInRole(role) ?? false;
}
