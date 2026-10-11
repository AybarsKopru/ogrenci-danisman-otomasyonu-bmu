using System.Collections.Concurrent;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudentAdvisory.Infrastructure.Email;
using StudentAdvisory.Infrastructure.Persistence;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Email;

[Collection(ApiTestGroup.Name)]
public class EmailOutboxTests(ApiFactory factory)
{
    [Fact]
    public async Task Dispatcher_SendsDueEmails_ClearsContent_AndRetriesFailuresLater()
    {
        var okRecipient = $"ok-{Guid.NewGuid():N}@test.local";
        var failingRecipient = $"fail-{Guid.NewGuid():N}@test.local";
        var sender = new FakeEmailSender(failFor: failingRecipient);
        await using var host = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddScoped<IEmailSender>(_ => sender)));

        var now = DateTimeOffset.UtcNow;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.OutboxEmails.Add(new OutboxEmail(okRecipient, "Konu", "<p>gizli bağlantı</p>", "gizli bağlantı", now));
            db.OutboxEmails.Add(new OutboxEmail(failingRecipient, "Konu", "<p>x</p>", "x", now));
            await db.SaveChangesAsync();

            await scope.ServiceProvider.GetRequiredService<EmailOutboxDispatcher>().DispatchDueAsync(CancellationToken.None);
        }

        Assert.Contains(sender.Sent, m => m.To == okRecipient && m.TextBody == "gizli bağlantı");

        var sentEmail = await factory.WithDbContextAsync(db => db.OutboxEmails.AsNoTracking().SingleAsync(e => e.To == okRecipient));
        Assert.NotNull(sentEmail.SentAt);
        Assert.Empty(sentEmail.TextBody); // gönderildikten sonra içerik (bağlantı/token) silinir

        var failedEmail = await factory.WithDbContextAsync(db => db.OutboxEmails.AsNoTracking().SingleAsync(e => e.To == failingRecipient));
        Assert.Null(failedEmail.SentAt);
        Assert.Equal(1, failedEmail.Attempts);
        Assert.True(failedEmail.NextAttemptAt > now);
        Assert.Contains("SMTP", failedEmail.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dispatcher_TreatsProviderTimeoutAsFailedAttempt()
    {
        // HttpClient zaman aşımı TaskCanceledException'dır; uygulama kapanmıyorsa bu bir gönderim hatasıdır.
        // Hata yakalanmasaydı arka plan servisinden taşar ve .NET bütün uygulamayı durdururdu.
        var recipient = $"timeout-{Guid.NewGuid():N}@test.local";
        await using var host = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddScoped<IEmailSender>(_ => new TimingOutEmailSender())));

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.OutboxEmails.Add(new OutboxEmail(recipient, "Konu", "<p>x</p>", "x", DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();

            await scope.ServiceProvider.GetRequiredService<EmailOutboxDispatcher>().DispatchDueAsync(CancellationToken.None);
        }

        var email = await factory.WithDbContextAsync(db => db.OutboxEmails.AsNoTracking().SingleAsync(e => e.To == recipient));
        Assert.Null(email.SentAt);
        Assert.Equal(1, email.Attempts);
    }

    private sealed class TimingOutEmailSender : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) =>
            throw new TaskCanceledException("İstek zaman aşımına uğradı (test).", new TimeoutException());
    }

    private sealed class FakeEmailSender(string failFor) : IEmailSender
    {
        public ConcurrentBag<EmailMessage> Sent { get; } = [];

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            if (message.To == failFor)
            {
                throw new InvalidOperationException("SMTP sunucusuna bağlanılamadı (test).");
            }

            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}
