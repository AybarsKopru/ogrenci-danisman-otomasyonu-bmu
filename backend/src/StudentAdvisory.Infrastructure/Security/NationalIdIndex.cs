using System.Security.Cryptography;
using System.Text;
using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Infrastructure.Security;

/// <summary>
/// TC kimlik no için HMAC-SHA256 tabanlı arama özeti (blind index). Anahtar, şifreleme anahtarından HKDF ile
/// türetilir; ayrı bir gizli bilgi gerekmez. Anahtar bilinmeden özetten TC'ye ulaşılamaz (11 haneli bir sayı
/// için düz SHA-256 kaba kuvvetle kırılabilirdi, anahtarlı özet kırılamaz).
/// </summary>
public sealed class NationalIdIndex : INationalIdIndex
{
    private static readonly byte[] DerivationInfo = "StudentAdvisory.NationalIdIndex.v1"u8.ToArray();

    private readonly byte[] _key;

    public NationalIdIndex(byte[] encryptionKey)
    {
        ArgumentNullException.ThrowIfNull(encryptionKey);
        _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, encryptionKey, 32, salt: null, info: DerivationInfo);
    }

    public string Compute(string nationalId)
    {
        ArgumentNullException.ThrowIfNull(nationalId);
        return Convert.ToHexStringLower(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(nationalId.Trim())));
    }
}
