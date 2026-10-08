using Microsoft.Extensions.Options;

namespace StudentAdvisory.Application.Registration;

/// <summary>KVKK aydınlatma metnini (uygulamaya gömülü Markdown dosyası) ve güncel sürümünü verir.</summary>
public sealed class PrivacyNoticeProvider(IOptions<RegistrationOptions> options)
{
    private const string ResourceName = "StudentAdvisory.Application.Legal.kvkk-aydinlatma-metni.md";

    private static readonly Lazy<string> Content = new(() =>
    {
        using var stream = typeof(PrivacyNoticeProvider).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Gömülü kaynak bulunamadı: {ResourceName}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });

    public PrivacyNoticeDto Get() =>
        new(options.Value.KvkkConsentVersion, "Kişisel Verilerin Korunması Hakkında Aydınlatma Metni", Content.Value);
}
