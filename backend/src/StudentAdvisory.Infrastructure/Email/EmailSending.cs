using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using StudentAdvisory.Infrastructure.Persistence;

namespace StudentAdvisory.Infrastructure.Email;

public sealed record EmailMessage(string To, string Subject, string HtmlBody, string TextBody);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>SMTP ile e-posta gönderir (MailKit). Yerelde Mailpit, canlıda okulun / bir sağlayıcının SMTP sunucusu.</summary>
public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var settings = options.Value;

        using var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;
        mime.Body = new BodyBuilder { HtmlBody = message.HtmlBody, TextBody = message.TextBody }.ToMessageBody();

        using var client = new SmtpClient();
        var security = settings.Smtp.Security switch
        {
            SmtpSecurity.None => SecureSocketOptions.None,
            SmtpSecurity.SslOnConnect => SecureSocketOptions.SslOnConnect,
            _ => SecureSocketOptions.StartTls,
        };

        await client.ConnectAsync(settings.Smtp.Host, settings.Smtp.Port, security, cancellationToken);
        if (!string.IsNullOrEmpty(settings.Smtp.Username))
        {
            await client.AuthenticateAsync(settings.Smtp.Username, settings.Smtp.Password ?? string.Empty, cancellationToken);
        }

        await client.SendAsync(mime, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }
}

/// <summary>
/// Brevo'nun HTTP API'siyle e-posta gönderir (https://developers.brevo.com/reference/sendtransacemail).
/// Canlıda kullanılır: Render'ın ücretsiz planı SMTP portlarını engeller. Hata olursa outbox yeniden dener.
/// </summary>
public sealed partial class BrevoEmailSender(HttpClient httpClient, IOptions<EmailOptions> options, ILogger<BrevoEmailSender> logger) : IEmailSender
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    // İnternette hiçbir zaman var olamayan alan adları (RFC 2606, 6761, 6762): demo hesapları (*@demo.local) gibi.
    // Bunlara gönderilen e-posta geri döner; geri dönüşler artarsa sağlayıcı hesabı askıya alabilir.
    private static readonly string[] ReservedTopLevelDomains = ["local", "test", "example", "invalid", "localhost"];
    private static readonly string[] ReservedDomains = ["example.com", "example.net", "example.org"];

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var settings = options.Value;

        if (IsUndeliverable(message.To))
        {
            LogUndeliverableSkipped(logger);
            return;
        }

        var email = new BrevoEmail(
            new BrevoAddress(settings.FromAddress, settings.FromName),
            [new BrevoAddress(message.To)],
            message.Subject,
            message.HtmlBody,
            message.TextBody);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("smtp/email", UriKind.Relative))
        {
            Content = JsonContent.Create(email, options: Json),
        };
        request.Headers.Add("api-key", settings.Brevo.ApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(request, cancellationToken);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new EmailSendException($"Brevo {httpClient.Timeout.TotalSeconds:0} sn içinde yanıt vermedi.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new EmailSendException($"Brevo'ya bağlanılamadı: {ex.Message}", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new EmailSendException($"Brevo e-postayı kabul etmedi (HTTP {(int)response.StatusCode}): {ErrorSummary(body)}");
            }
        }
    }

    public static bool IsUndeliverable(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        var domain = address[(address.LastIndexOf('@') + 1)..].TrimEnd('.');
        var topLevel = domain[(domain.LastIndexOf('.') + 1)..];
        return ReservedTopLevelDomains.Contains(topLevel, StringComparer.OrdinalIgnoreCase)
            || ReservedDomains.Any(d => domain.Equals(d, StringComparison.OrdinalIgnoreCase)
                || domain.EndsWith("." + d, StringComparison.OrdinalIgnoreCase));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Ayrılmış (var olamayan) bir alan adına e-posta gönderilmedi")]
    private static partial void LogUndeliverableSkipped(ILogger logger);

    /// <summary>Brevo'nun hata yanıtından kısa bir açıklama ({"code": "...", "message": "..."}).</summary>
    private static string ErrorSummary(string body)
    {
        try
        {
            var error = JsonSerializer.Deserialize<BrevoError>(body, Json);
            if (error?.Code is not null || error?.Message is not null)
            {
                body = $"{error.Code}: {error.Message}";
            }
        }
        catch (JsonException)
        {
            // JSON değilse gövdenin başı yazılır
        }

        return body.Length > 300 ? body[..300] : body;
    }

    private sealed record BrevoAddress(string Email, string? Name = null);

    private sealed record BrevoEmail(BrevoAddress Sender, BrevoAddress[] To, string Subject, string HtmlContent, string TextContent);

    private sealed record BrevoError(string? Code, string? Message);
}

/// <summary>E-posta sağlayıcısı e-postayı kabul etmedi veya ulaşılamadı; outbox daha sonra yeniden dener.</summary>
public sealed class EmailSendException : Exception
{
    public EmailSendException()
        : this("E-posta gönderilemedi.")
    {
    }

    public EmailSendException(string message)
        : base(message)
    {
    }

    public EmailSendException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Kuyruktaki zamanı gelmiş e-postaları gönderir.</summary>
public sealed partial class EmailOutboxDispatcher(
    AppDbContext db,
    IEmailSender sender,
    IOptions<EmailOptions> options,
    TimeProvider timeProvider,
    ILogger<EmailOutboxDispatcher> logger)
{
    public async Task<int> DispatchDueAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var due = await db.OutboxEmails
            .Where(e => e.SentAt == null && e.Attempts < OutboxEmail.MaxAttempts && e.NextAttemptAt <= now)
            .OrderBy(e => e.CreatedAt)
            .Take(options.Value.Outbox.BatchSize)
            .ToListAsync(cancellationToken);

        var sent = 0;
        foreach (var email in due)
        {
            try
            {
                await sender.SendAsync(new EmailMessage(email.To, email.Subject, email.HtmlBody, email.TextBody), cancellationToken);
                email.MarkSent(timeProvider.GetUtcNow());
                sent++;
            }
            // Zaman aşımı da (TaskCanceledException) gönderim hatasıdır; yalnızca uygulama kapanırken iptal sayılır.
            // Aksi halde hata arka plan servisinden taşar ve .NET bütün uygulamayı durdurur.
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                email.MarkFailed(timeProvider.GetUtcNow(), ex.Message);
                LogSendFailed(logger, ex, email.Id, email.Attempts);
            }
        }

        if (due.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return sent;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "E-posta {EmailId} gönderilemedi (deneme {Attempt})")]
    private static partial void LogSendFailed(ILogger logger, Exception exception, Guid emailId, int attempt);
}

/// <summary>Arka planda belirli aralıklarla e-posta kuyruğunu işler.</summary>
public sealed partial class EmailOutboxWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<EmailOptions> options,
    TimeProvider timeProvider,
    ILogger<EmailOutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var outbox = options.Value.Outbox;
        if (!outbox.Enabled)
        {
            LogDisabled(logger);
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(outbox.PollIntervalSeconds), timeProvider);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<EmailOutboxDispatcher>().DispatchDueAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                LogDispatchFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "E-posta gönderimi kapalı (Email:Outbox:Enabled=false); e-postalar kuyrukta bekleyecek")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "E-posta kuyruğu işlenirken hata oluştu")]
    private static partial void LogDispatchFailed(ILogger logger, Exception exception);
}
