using System.Security.Claims;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Api.Http;

/// <summary>
/// Log kayıtlarının bağlamı: kullanıcı token'dan, IP adresi bağlantıdan (reverse proxy arkasında gerçek istemci IP'si),
/// takip numarası isteğin trace kimliğinden okunur. Arka plan işlerinde HTTP isteği yoktur; kullanıcı ActAs ile verilir.
/// </summary>
public sealed class HttpAuditContext(IHttpContextAccessor httpContextAccessor) : IAuditContext
{
    private Guid? _actingUserId;

    public Guid? UserId =>
        _actingUserId
        ?? (Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirstValue(AppClaimTypes.Subject), out var userId) ? userId : null);

    // "::ffff:10.0.0.1" gibi IPv6 içine gömülü IPv4 adresleri düz IPv4 olarak yazılır (filtrelemede tutarlılık için)
    public string? IpAddress => httpContextAccessor.HttpContext?.Connection.RemoteIpAddress is { } ip
        ? (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString()
        : null;

    public string? TraceId => httpContextAccessor.HttpContext is { } context ? ApiProblems.TraceId(context) : null;

    public void ActAs(Guid userId) => _actingUserId = userId;
}
