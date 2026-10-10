using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Infrastructure.Security;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Security;

/// <summary>
/// E-posta bağlantılarını (davet, şifre sıfırlama, doğrulama) imzalayan anahtarlar veritabanında şifreli durmalı:
/// veritabanının bir kopyasını ele geçiren biri sahte "şifre sıfırla" bağlantısı üretememeli.
/// </summary>
[Collection(ApiTestGroup.Name)]
public class DataProtectionKeyTests(ApiFactory factory)
{
    [Fact]
    public async Task StoredKeys_AreEncrypted_AndCanBeDecryptedWithEncryptionKey()
    {
        // Bir bağlantı üretilsin ki anahtar oluşup veritabanına yazılsın
        var user = await factory.CreateUserAsync(Domain.Common.Roles.SchoolOfficial);
        using var client = factory.CreateApiClient();
        using var _ = await client.PostJsonAsync("/api/v1/auth/forgot-password", new { email = user.Email });

        var keys = await factory.WithDbContextAsync(db => db.DataProtectionKeys.Select(k => k.Xml!).ToListAsync());
        Assert.NotEmpty(keys);
        foreach (var xml in keys)
        {
            Assert.DoesNotContain("<masterKey", xml, StringComparison.Ordinal);
            Assert.Contains(typeof(AesGcmXmlDecryptor).FullName!, xml, StringComparison.Ordinal);

            var encrypted = XElement.Parse(xml).Descendants("encryptedKey").Single();
            var decrypted = new AesGcmXmlDecryptor(factory.Services).Decrypt(encrypted);
            Assert.Equal("masterKey", decrypted.Name.LocalName);
        }
    }
}
