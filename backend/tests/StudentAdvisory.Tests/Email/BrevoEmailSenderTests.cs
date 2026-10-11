using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StudentAdvisory.Infrastructure.Email;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Email;

/// <summary>Canlıda e-postalar Brevo'nun HTTP API'siyle gönderilir (Render'ın ücretsiz planı SMTP'yi engeller).</summary>
[Collection(ApiTestGroup.Name)]
public class BrevoEmailSenderTests(ApiFactory factory)
{
    private const string ApiKey = "test-brevo-anahtari";

    [Fact]
    public async Task Send_PostsTransactionalEmailToBrevoApi()
    {
        var handler = new FakeBrevo(_ => new HttpResponseMessage(HttpStatusCode.Created)
        {
            Content = JsonContent.Create(new { messageId = "<1@brevo>" }),
        });

        await CreateSender(handler).SendAsync(
            new EmailMessage("ogrenci@ogr.okul.edu.tr", "E-posta doğrulama", "<p>Merhaba</p>", "Merhaba"),
            CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://api.brevo.test/v3/smtp/email", request.Uri);
        Assert.Equal(ApiKey, request.ApiKey);

        using var json = JsonDocument.Parse(request.Body);
        var root = json.RootElement;
        Assert.Equal("no-reply@okul.edu.tr", root.GetProperty("sender").GetProperty("email").GetString());
        Assert.Equal("Öğrenci Danışman Sistemi", root.GetProperty("sender").GetProperty("name").GetString());
        var to = Assert.Single(root.GetProperty("to").EnumerateArray());
        Assert.Equal("ogrenci@ogr.okul.edu.tr", to.GetProperty("email").GetString());
        Assert.False(to.TryGetProperty("name", out _));
        Assert.Equal("E-posta doğrulama", root.GetProperty("subject").GetString());
        Assert.Equal("<p>Merhaba</p>", root.GetProperty("htmlContent").GetString());
        Assert.Equal("Merhaba", root.GetProperty("textContent").GetString());
    }

    [Fact]
    public async Task RejectedEmail_ThrowsSendErrorWithBrevoReason_WithoutApiKey()
    {
        var handler = new FakeBrevo(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = JsonContent.Create(new { code = "unauthorized", message = "Key not found" }),
        });

        var error = await Assert.ThrowsAsync<EmailSendException>(() =>
            CreateSender(handler).SendAsync(new EmailMessage("a@okul.edu.tr", "Konu", "<p>x</p>", "x"), CancellationToken.None));

        Assert.Contains("HTTP 401", error.Message, StringComparison.Ordinal);
        Assert.Contains("unauthorized: Key not found", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ApiKey, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Timeout_IsSendError_NotShutdown()
    {
        // HttpClient zaman aşımında TaskCanceledException fırlatır; bu, uygulama kapanıyor sanılmamalı
        // (sanılsaydı hata arka plan servisinden taşar ve .NET bütün uygulamayı durdururdu)
        var handler = new FakeBrevo(_ => throw new TaskCanceledException("zaman aşımı", new TimeoutException()));

        var error = await Assert.ThrowsAsync<EmailSendException>(() =>
            CreateSender(handler).SendAsync(new EmailMessage("a@okul.edu.tr", "Konu", "<p>x</p>", "x"), CancellationToken.None));

        Assert.Contains("yanıt vermedi", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ogrenci1@demo.local", true)]
    [InlineData("kisi@ornek.test", true)]
    [InlineData("kisi@example.com", true)]
    [InlineData("kisi@posta.example.org", true)]
    [InlineData("kisi@LOCALHOST", true)]
    [InlineData("ogrenci@ogr.okul.edu.tr", false)]
    [InlineData("kisi@gmail.com", false)]
    [InlineData("kisi@example.com.tr", false)]
    public async Task ReservedDomains_AreNeverSentToBrevo(string address, bool skipped)
    {
        // Demo hesapları (*@demo.local) gibi var olamayan adreslere gönderim geri döner ve sağlayıcı hesabına zarar verir
        var handler = new FakeBrevo(_ => new HttpResponseMessage(HttpStatusCode.Created));

        await CreateSender(handler).SendAsync(new EmailMessage(address, "Konu", "<p>x</p>", "x"), CancellationToken.None);

        Assert.Equal(skipped, BrevoEmailSender.IsUndeliverable(address));
        Assert.Equal(skipped ? 0 : 1, handler.Requests.Count);
    }

    [Fact]
    public async Task ProviderSetting_SelectsBrevoSender()
    {
        await using var host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Email:Provider", "Brevo");
            builder.UseSetting("Email:Brevo:ApiKey", ApiKey);
        });

        await using var scope = host.Services.CreateAsyncScope();

        Assert.IsType<BrevoEmailSender>(scope.ServiceProvider.GetRequiredService<IEmailSender>());
    }

    [Fact]
    public async Task BrevoWithoutApiKey_PreventsStartup()
    {
        await using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("Email:Provider", "Brevo"));

        var error = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains("Email:Brevo:ApiKey", error.ToString(), StringComparison.Ordinal);
    }

    private static BrevoEmailSender CreateSender(FakeBrevo handler)
    {
        var options = new EmailOptions
        {
            Provider = EmailProvider.Brevo,
            FromAddress = "no-reply@okul.edu.tr",
            Brevo = { ApiKey = ApiKey },
        };
#pragma warning disable CA2000 // HttpClient gönderici ile birlikte test sonunda bırakılır
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.brevo.test/v3/") };
#pragma warning restore CA2000
        return new BrevoEmailSender(client, Options.Create(options), NullLogger<BrevoEmailSender>.Instance);
    }

    private sealed record RecordedRequest(HttpMethod Method, string? Uri, string? ApiKey, string Body);

    private sealed class FakeBrevo(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            var apiKey = request.Headers.TryGetValues("api-key", out var values) ? values.Single() : null;
            Requests.Add(new RecordedRequest(request.Method, request.RequestUri?.ToString(), apiKey, body));
            return respond(request);
        }
    }
}
