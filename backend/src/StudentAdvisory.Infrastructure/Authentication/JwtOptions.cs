using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace StudentAdvisory.Infrastructure.Authentication;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "StudentAdvisory";
    public string Audience { get; set; } = "StudentAdvisory";

    /// <summary>En az 32 karakterlik gizli anahtar. Yalnızca .env / ortam değişkeninden gelir.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}
