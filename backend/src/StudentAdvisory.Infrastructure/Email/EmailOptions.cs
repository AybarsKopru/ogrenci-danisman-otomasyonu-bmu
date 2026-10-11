namespace StudentAdvisory.Infrastructure.Email;

public sealed class AppOptions
{
    public const string SectionName = "App";

    public string Name { get; set; } = "Öğrenci Danışman Sistemi";

    /// <summary>
    /// Kullanıcıların tarayıcıda açtığı adres (ör. https://danisman.okul.edu.tr). E-postalardaki bağlantılar
    /// (doğrulama, şifre sıfırlama, davet) bu adrese göre oluşturulur.
    /// </summary>
    public string PublicBaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Bağlantılar token taşıdığı için adres https olmalıdır; http yalnızca bu bilgisayardaki deneme sistemleri
    /// (localhost / 127.0.0.1) için kabul edilir.
    /// </summary>
    public static bool IsValidBaseUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback));
}

public enum EmailProvider
{
    /// <summary>SMTP sunucusu (yerelde Mailpit, okulun kendi e-posta sunucusu).</summary>
    Smtp,

    /// <summary>
    /// Brevo'nun HTTP API'si. Canlıda kullanılır: Render'ın ücretsiz planı SMTP portlarını (25/465/587) engeller.
    /// </summary>
    Brevo,
}

public enum SmtpSecurity
{
    /// <summary>Şifrelemesiz (yalnızca yerel geliştirmede, ör. Mailpit).</summary>
    None,

    /// <summary>Bağlandıktan sonra TLS'e geçer (genelde 587 portu).</summary>
    StartTls,

    /// <summary>Doğrudan TLS ile bağlanır (genelde 465 portu).</summary>
    SslOnConnect,
}

public sealed class SmtpOptions
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;
    public SmtpSecurity Security { get; set; } = SmtpSecurity.StartTls;
    public string? Username { get; set; }
    public string? Password { get; set; }
}

public sealed class BrevoOptions
{
    /// <summary>Brevo API anahtarı (gizli bilgi: yalnızca ortam değişkeninde tutulur).</summary>
    public string? ApiKey { get; set; }

    public Uri BaseUrl { get; set; } = new("https://api.brevo.com/v3/");

    public int TimeoutSeconds { get; set; } = 30;
}

public sealed class OutboxOptions
{
    /// <summary>Kapalıysa e-postalar kuyrukta bekler, gönderilmez (testlerde kullanılır).</summary>
    public bool Enabled { get; set; } = true;

    public int PollIntervalSeconds { get; set; } = 5;
    public int BatchSize { get; set; } = 20;
}

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string FromAddress { get; set; } = "no-reply@localhost";
    public string FromName { get; set; } = "Öğrenci Danışman Sistemi";
    public EmailProvider Provider { get; set; } = EmailProvider.Smtp;
    public SmtpOptions Smtp { get; set; } = new();
    public BrevoOptions Brevo { get; set; } = new();
    public OutboxOptions Outbox { get; set; } = new();
}
