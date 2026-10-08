using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Infrastructure.Identity;

namespace StudentAdvisory.Infrastructure.Authentication;

public sealed class TokenService(IOptions<JwtOptions> options, TimeProvider timeProvider)
{
    private readonly JsonWebTokenHandler _handler = new();

    /// <summary>Kısa ömürlü access token (JWT) üretir. Kullanıcının rolleri token'a eklenir.</summary>
    public (string Token, DateTimeOffset ExpiresAt) CreateAccessToken(ApplicationUser user, IEnumerable<string> roles)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(roles);

        var jwt = options.Value;
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(jwt.AccessTokenMinutes);

        var identity = new ClaimsIdentity(
        [
            new Claim(AppClaimTypes.Subject, user.Id.ToString()),
            new Claim(AppClaimTypes.Email, user.Email ?? string.Empty),
            new Claim(AppClaimTypes.Name, user.FullName),
            new Claim(AppClaimTypes.SessionStamp, SessionValidator.Compute(user.SecurityStamp)),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        ]);
        foreach (var role in roles)
        {
            identity.AddClaim(new Claim(AppClaimTypes.Role, role));
        }

        if (user.MustChangePassword)
        {
            identity.AddClaim(new Claim(AppClaimTypes.MustChangePassword, "true"));
        }

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Subject = identity,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(jwt.CreateSigningKey(), SecurityAlgorithms.HmacSha256),
        });

        return (token, expiresAt);
    }

    /// <summary>Tahmin edilemez, 64 baytlık rastgele refresh token.</summary>
    public static string GenerateRefreshToken() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));

    public static string HashRefreshToken(string refreshToken)
    {
        ArgumentNullException.ThrowIfNull(refreshToken);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
    }
}
