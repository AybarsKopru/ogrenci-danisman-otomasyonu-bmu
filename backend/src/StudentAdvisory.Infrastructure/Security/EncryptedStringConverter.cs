using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace StudentAdvisory.Infrastructure.Security;

/// <summary>EF Core dönüştürücüsü: alan veritabanına yazılırken şifrelenir, okunurken çözülür.</summary>
public sealed class EncryptedStringConverter(IFieldEncryptor encryptor)
    : ValueConverter<string, string>(
        plaintext => encryptor.Encrypt(plaintext),
        ciphertext => encryptor.Decrypt(ciphertext));
