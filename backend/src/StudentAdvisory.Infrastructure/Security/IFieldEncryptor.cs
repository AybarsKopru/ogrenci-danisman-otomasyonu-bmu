namespace StudentAdvisory.Infrastructure.Security;

/// <summary>Veritabanındaki hassas alanları (TC kimlik no, danışman notları) şifreler ve çözer.</summary>
public interface IFieldEncryptor
{
    string Encrypt(string plaintext);

    string Decrypt(string ciphertext);
}
