using System.Security.Cryptography;
using System.Text;

namespace StudentAdvisory.Infrastructure.Security;

/// <summary>
/// AES-256-GCM ile alan şifreleme. Her şifrelemede rastgele nonce kullanılır, yani aynı değer
/// her seferinde farklı görünür. GCM etiketi sayesinde veritabanında değiştirilmiş veri çözülürken fark edilir.
/// Saklama biçimi: "v1:" + base64(nonce | etiket | şifreli metin).
/// </summary>
public sealed class AesGcmFieldEncryptor : IFieldEncryptor
{
    public const int KeySize = 32;

    private const string Prefix = "v1:";
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key;

    public AesGcmFieldEncryptor(byte[] key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length != KeySize)
        {
            throw new ArgumentException($"Şifreleme anahtarı {KeySize} bayt olmalı.", nameof(key));
        }

        _key = (byte[])key.Clone();
    }

    public string Encrypt(string plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);

        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var payload = new byte[NonceSize + TagSize + plainBytes.Length];
        var nonce = payload.AsSpan(0, NonceSize);
        var tag = payload.AsSpan(NonceSize, TagSize);
        var cipher = payload.AsSpan(NonceSize + TagSize);

        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plainBytes, cipher, tag);

        return Prefix + Convert.ToBase64String(payload);
    }

    public string Decrypt(string ciphertext)
    {
        ArgumentNullException.ThrowIfNull(ciphertext);
        if (!ciphertext.StartsWith(Prefix, StringComparison.Ordinal))
        {
            throw new CryptographicException("Bilinmeyen şifreli veri biçimi.");
        }

        var payload = Convert.FromBase64String(ciphertext[Prefix.Length..]);
        if (payload.Length < NonceSize + TagSize)
        {
            throw new CryptographicException("Şifreli veri eksik veya bozuk.");
        }

        var plainBytes = new byte[payload.Length - NonceSize - TagSize];
        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(
            payload.AsSpan(0, NonceSize),
            payload.AsSpan(NonceSize + TagSize),
            payload.AsSpan(NonceSize, TagSize),
            plainBytes);

        return Encoding.UTF8.GetString(plainBytes);
    }
}
