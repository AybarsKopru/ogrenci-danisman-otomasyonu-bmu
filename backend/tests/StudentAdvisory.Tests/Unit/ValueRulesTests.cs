using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Registration;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Email;

namespace StudentAdvisory.Tests.Unit;

/// <summary>Veritabanı gerektirmeyen kural testleri.</summary>
public class ValueRulesTests
{
    [Theory]
    [InlineData("10000000146", true)] // bilinen geçerli örnek
    [InlineData("10000000147", false)] // son hane hatalı
    [InlineData("00000000146", false)] // 0 ile başlayamaz
    [InlineData("1000000014", false)] // 10 hane
    [InlineData("1000000014a", false)] // harf içeriyor
    [InlineData("", false)]
    [InlineData(null, false)]
    public void TurkishNationalId_ValidatesChecksum(string? value, bool expected)
    {
        Assert.Equal(expected, TurkishNationalId.IsValid(value));
    }

    [Fact]
    public void TurkishNationalId_CompleteProducesValidNumbers_AndMaskHidesMiddle()
    {
        var id = TurkishNationalId.Complete("123456789");

        Assert.True(TurkishNationalId.IsValid(id));
        Assert.Equal($"12*******{id[^2..]}", TurkishNationalId.Mask(id));
    }

    [Theory]
    [InlineData("0532 123 45 67", "+905321234567")]
    [InlineData("532-123-4567", "+905321234567")]
    [InlineData("+90 (532) 123 45 67", "+905321234567")]
    [InlineData("905321234567", "+905321234567")]
    [InlineData("0312 555 44 33", "+903125554433")]
    [InlineData("+49 30 1234567", "+49301234567")]
    public void PhoneNumber_NormalizesToE164(string input, string expected)
    {
        Assert.True(PhoneNumber.TryNormalize(input, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("0132 123 45 67")] // alan kodu 1 ile başlayamaz
    [InlineData("0532 123 45 6x")]
    [InlineData("05321234567+")]
    [InlineData("")]
    public void PhoneNumber_RejectsInvalidNumbers(string input)
    {
        Assert.False(PhoneNumber.TryNormalize(input, out _));
    }

    [Fact]
    public void SearchText_FoldsTurkishCharacters()
    {
        Assert.Equal("sukru caglayan iigosu", SearchText.Fold("ŞÜKRÜ", "Çağlayan", "İIĞÖŞÜ"));
    }

    [Fact]
    public void LikePattern_EscapesWildcards()
    {
        Assert.Equal(@"%100\%\_a\\b%", LikePattern.Contains(@"100%_a\b"));
    }

    [Theory]
    [InlineData("ali@ogr.okul.edu.tr", true)]
    [InlineData("ALI@OGR.OKUL.EDU.TR", true)]
    [InlineData("ali@gmail.com", false)]
    [InlineData("ali@sahte-ogr.okul.edu.tr", false)]
    public void RegistrationOptions_RestrictsEmailDomains(string email, bool expected)
    {
        var options = new RegistrationOptions();
        options.AllowedEmailDomains.Add("ogr.okul.edu.tr");

        Assert.Equal(expected, options.IsEmailDomainAllowed(email));
    }

    [Fact]
    public void RegistrationOptions_IgnoresBlankDomainsComingFromEnvironment()
    {
        // docker-compose'da REGISTRATION_EMAIL_DOMAIN boş bırakılınca listeye "" gelir: tüm adresler kabul edilmeli
        var options = new RegistrationOptions();
        options.AllowedEmailDomains.Add("");
        options.AllowedEmailDomains.Add("  ");

        Assert.True(options.IsEmailDomainAllowed("ali@gmail.com"));
        Assert.Empty(options.EffectiveEmailDomains);
    }

    [Fact]
    public void Student_RejectsInvalidNationalIdAtDomainLevel()
    {
        var personal = new PersonalDetails("Ali", "Veli", "12345678901", new DateOnly(2005, 1, 1), null, Gender.Male, "TR");
        var school = new SchoolDetails("2024001", Guid.NewGuid(), 1, new DateOnly(2024, 9, 1));
        var contact = new ContactDetails("+905321234567", null, null, null, null);
        GuardianDetails[] guardians = [new(GuardianRelationship.Mother, "Anne", "+905321234568", null, true)];

        var error = Assert.Throws<DomainRuleException>(() =>
            Student.Register(Guid.NewGuid(), "a@test.local", personal, school, contact, guardians, "v1", DateTimeOffset.UtcNow));

        Assert.Equal("student.invalid_national_id", error.Code);
    }

    [Fact]
    public void EmailTemplates_EncodeUserInputAgainstHtmlInjection()
    {
        var content = EmailTemplates.RegistrationRejected("Sistem", "<script>alert(1)</script>", "<a href='http://kotu.site'>tıkla</a>", "https://okul/giris");

        Assert.DoesNotContain("<script>", content.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("<a href='http://kotu.site'>", content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", content.HtmlBody, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://danisman.okul.edu.tr", true)]
    [InlineData("http://localhost:8080", true)]
    [InlineData("http://127.0.0.1:8180", true)]
    [InlineData("http://danisman.okul.edu.tr", false)]
    [InlineData("https://danisman.okul.edu.tr?x=1", false)]
    [InlineData("ftp://danisman.okul.edu.tr", false)]
    [InlineData("danisman.okul.edu.tr", false)]
    public void PublicBaseUrl_MustBeHttpsExceptOnThisComputer(string url, bool valid)
    {
        // E-postadaki bağlantılar tek kullanımlık token taşır; şifresiz http üzerinden gitmemeli
        Assert.Equal(valid, AppOptions.IsValidBaseUrl(url));
    }
}
