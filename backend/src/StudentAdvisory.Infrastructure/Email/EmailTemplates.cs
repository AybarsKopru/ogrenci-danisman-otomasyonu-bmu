using System.Net;

namespace StudentAdvisory.Infrastructure.Email;

public sealed record EmailContent(string Subject, string HtmlBody, string TextBody);

/// <summary>
/// Türkçe e-posta şablonları. Kullanıcıdan gelen tüm değerler (ad, gerekçe) HTML'e yazılmadan önce
/// kodlanır; böylece e-postaya zararlı HTML/bağlantı enjekte edilemez.
/// </summary>
public static class EmailTemplates
{
    public static EmailContent EmailConfirmation(string appName, string fullName, string link, int retentionDays) => Build(
        appName,
        "E-posta adresinizi doğrulayın",
        fullName,
        [
            "Öğrenci kaydınız alındı. Kaydınızın Öğrenci İşleri onayına sunulabilmesi için e-posta adresinizi doğrulayın.",
            "Bağlantı 3 gün geçerlidir.",
            $"Kayıt tarihinden itibaren {retentionDays} gün içinde e-postası doğrulanmayan kayıtlar silinir; bu durumda yeniden kayıt olmanız gerekir.",
        ],
        ("E-postamı doğrula", link));

    public static EmailContent Invitation(string appName, string fullName, string link) => Build(
        appName,
        "Hesabınız oluşturuldu",
        fullName,
        [
            $"{appName} için sizin adınıza bir hesap oluşturuldu. Aşağıdaki bağlantıyla şifrenizi belirleyerek hesabınızı etkinleştirin.",
            "Bağlantı 7 gün geçerlidir. Bu e-postayı beklemiyorsanız dikkate almayın.",
        ],
        ("Şifremi belirle", link));

    public static EmailContent PasswordReset(string appName, string fullName, string link) => Build(
        appName,
        "Şifre sıfırlama",
        fullName,
        [
            "Şifrenizi sıfırlamak için bir istek aldık. Aşağıdaki bağlantıyla yeni şifrenizi belirleyebilirsiniz.",
            "Bağlantı 2 saat geçerlidir ve yalnızca bir kez kullanılabilir. Bu isteği siz yapmadıysanız bu e-postayı dikkate almayın; şifreniz değişmez.",
        ],
        ("Yeni şifre belirle", link));

    public static EmailContent RegistrationApproved(string appName, string fullName, string loginLink) => Build(
        appName,
        "Kaydınız onaylandı",
        fullName,
        [
            "Öğrenci kaydınız Öğrenci İşleri tarafından onaylandı.",
            "Danışmanınız atandığında ayrıca bilgilendirileceksiniz. Bilgilerinizi sisteme giriş yaparak görüntüleyebilir ve güncelleyebilirsiniz.",
        ],
        ("Giriş yap", loginLink));

    public static EmailContent RegistrationRejected(string appName, string fullName, string reason, string loginLink) => Build(
        appName,
        "Kaydınız için düzeltme gerekiyor",
        fullName,
        [
            "Öğrenci kaydınız Öğrenci İşleri tarafından aşağıdaki gerekçeyle reddedildi:",
            $"„{reason}”",
            "Sisteme giriş yapıp bilgilerinizi düzelttikten sonra kaydınızı tekrar onaya gönderebilirsiniz.",
        ],
        ("Giriş yap", loginLink));

    public static EmailContent AdvisorAssigned(string appName, string fullName, string advisorName, string loginLink) => Build(
        appName,
        "Danışmanınız atandı",
        fullName,
        [
            $"Akademik danışmanınız {advisorName} olarak belirlendi.",
            "Danışmanınızın iletişim bilgilerini ve görüşme saatlerini sisteme giriş yaparak görebilirsiniz.",
        ],
        ("Giriş yap", loginLink));

    private static EmailContent Build(string appName, string title, string fullName, IReadOnlyList<string> paragraphs, (string Text, string Url) action)
    {
        var subject = $"{appName} - {title}";
        var greeting = $"Merhaba {fullName},";

        var html = $"""
            <!DOCTYPE html>
            <html lang="tr">
            <body style="margin:0;padding:24px;background:#f4f6f8;font-family:Segoe UI,Arial,sans-serif;color:#1f2933;">
              <table role="presentation" width="100%" style="max-width:560px;margin:0 auto;background:#ffffff;border-radius:8px;padding:32px;">
                <tr><td>
                  <h1 style="font-size:20px;margin:0 0 16px;">{Encode(title)}</h1>
                  <p style="margin:0 0 12px;">{Encode(greeting)}</p>
                  {string.Concat(paragraphs.Select(p => $"<p style=\"margin:0 0 12px;line-height:1.5;\">{Encode(p)}</p>"))}
                  <p style="margin:24px 0;">
                    <a href="{Encode(action.Url)}" style="background:#1d4ed8;color:#ffffff;padding:12px 20px;border-radius:6px;text-decoration:none;display:inline-block;">{Encode(action.Text)}</a>
                  </p>
                  <p style="margin:0;font-size:12px;color:#616e7c;">Düğme çalışmazsa bu adresi tarayıcınıza yapıştırın:<br>{Encode(action.Url)}</p>
                  <hr style="border:none;border-top:1px solid #e4e7eb;margin:24px 0;">
                  <p style="margin:0;font-size:12px;color:#616e7c;">Bu e-posta {Encode(appName)} tarafından otomatik gönderildi; lütfen yanıtlamayın.</p>
                </td></tr>
              </table>
            </body>
            </html>
            """;

        var text = string.Join(
            "\n\n",
            [greeting, .. paragraphs, $"{action.Text}: {action.Url}", $"Bu e-posta {appName} tarafından otomatik gönderildi; lütfen yanıtlamayın."]);

        return new EmailContent(subject, html, text);
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
