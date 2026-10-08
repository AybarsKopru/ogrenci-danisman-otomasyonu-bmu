using System.Security.Cryptography;
using StudentAdvisory.Infrastructure.Security;

namespace StudentAdvisory.Tests.Security;

public class FieldEncryptionTests
{
    private readonly AesGcmFieldEncryptor _encryptor = new(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public void EncryptThenDecrypt_ReturnsOriginalText()
    {
        const string text = "Görüşme notu: öğrenci ÇOK başarılı, şımarık değil. 😀";

        var decrypted = _encryptor.Decrypt(_encryptor.Encrypt(text));

        Assert.Equal(text, decrypted);
    }

    [Fact]
    public void Encrypt_SameTextTwice_ProducesDifferentCiphertexts()
    {
        Assert.NotEqual(_encryptor.Encrypt("12345678901"), _encryptor.Encrypt("12345678901"));
    }

    [Fact]
    public void Decrypt_WhenCiphertextWasTamperedWith_Throws()
    {
        var payload = Convert.FromBase64String(_encryptor.Encrypt("12345678901")["v1:".Length..]);
        payload[^1] ^= 0xFF;

        Assert.ThrowsAny<CryptographicException>(() => _encryptor.Decrypt("v1:" + Convert.ToBase64String(payload)));
    }

    [Fact]
    public void Decrypt_WithDifferentKey_Throws()
    {
        var ciphertext = _encryptor.Encrypt("12345678901");
        var otherEncryptor = new AesGcmFieldEncryptor(RandomNumberGenerator.GetBytes(32));

        Assert.ThrowsAny<CryptographicException>(() => otherEncryptor.Decrypt(ciphertext));
    }

    [Fact]
    public void Constructor_WithWrongKeyLength_Throws()
    {
        Assert.Throws<ArgumentException>(() => new AesGcmFieldEncryptor(new byte[16]));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("bu-base64-degil!", false)]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAA==", false)] // 16 bayt: çok kısa
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=", true)] // 32 bayt
    public void IsValidKey_AcceptsOnly32ByteBase64Keys(string? key, bool expected)
    {
        Assert.Equal(expected, EncryptionOptions.IsValidKey(key));
    }
}
