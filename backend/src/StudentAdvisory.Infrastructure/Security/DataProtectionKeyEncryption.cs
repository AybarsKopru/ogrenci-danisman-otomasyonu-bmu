using System.Security.Cryptography;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace StudentAdvisory.Infrastructure.Security;

/// <summary>
/// Data Protection anahtarlarını (davet / şifre sıfırlama / e-posta doğrulama bağlantılarını imzalar) veritabanına
/// yazmadan önce AES-256-GCM ile şifreler. Şifresiz saklansalardı veritabanının bir kopyasına ulaşan biri
/// herhangi bir hesap (Admin dahil) için geçerli bir şifre sıfırlama bağlantısı üretebilirdi.
/// Anahtar, şifreleme anahtarından HKDF ile türetilir; ayrı bir gizli bilgi gerekmez.
/// </summary>
public static class DataProtectionKeyEncryption
{
    private static readonly byte[] DerivationInfo = "StudentAdvisory.DataProtectionKeys.v1"u8.ToArray();

    internal static readonly XName EncryptedElementName = "encryptedKey";

    internal static AesGcmFieldEncryptor CreateEncryptor(byte[] encryptionKey) =>
        new(HKDF.DeriveKey(HashAlgorithmName.SHA256, encryptionKey, AesGcmFieldEncryptor.KeySize, salt: null, info: DerivationInfo));
}

public sealed class AesGcmXmlEncryptor(byte[] encryptionKey) : IXmlEncryptor
{
    private readonly AesGcmFieldEncryptor _encryptor = DataProtectionKeyEncryption.CreateEncryptor(encryptionKey);

    public EncryptedXmlInfo Encrypt(XElement plaintextElement)
    {
        ArgumentNullException.ThrowIfNull(plaintextElement);
        var element = new XElement(
            DataProtectionKeyEncryption.EncryptedElementName,
            new XComment(" Bu anahtar ENCRYPTION_KEY'den türetilen anahtarla şifrelidir. "),
            new XElement("value", _encryptor.Encrypt(plaintextElement.ToString(SaveOptions.DisableFormatting))));
        return new EncryptedXmlInfo(element, typeof(AesGcmXmlDecryptor));
    }
}

/// <summary>
/// Data Protection, çözücüyü veritabanındaki kayıttan tür adıyla oluşturur; bu yüzden
/// <see cref="IServiceProvider"/> alan bir kurucusu olmalıdır.
/// </summary>
public sealed class AesGcmXmlDecryptor(IServiceProvider services) : IXmlDecryptor
{
    private readonly AesGcmFieldEncryptor _encryptor = DataProtectionKeyEncryption.CreateEncryptor(
        services.GetRequiredService<IOptions<EncryptionOptions>>().Value.GetKeyBytes());

    public XElement Decrypt(XElement encryptedElement)
    {
        ArgumentNullException.ThrowIfNull(encryptedElement);
        var value = encryptedElement.Element("value")?.Value
            ?? throw new CryptographicException("Şifreli Data Protection anahtarı bozuk.");
        return XElement.Parse(_encryptor.Decrypt(value));
    }
}
