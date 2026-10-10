using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using StudentAdvisory.Application.SchoolRegistry;
using StudentAdvisory.Infrastructure.Identity;
using StudentAdvisory.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace StudentAdvisory.Tests.Fixtures;

/// <summary>
/// Testler için gerçek bir PostgreSQL container'ı (Testcontainers) başlatır ve API'yi ona bağlar.
/// Uygulama açılırken migration'lar ve seed (roller + ilk Admin) gerçekte olduğu gibi çalışır.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "Admin-Sifre-12345";
    public const string DefaultPassword = "Test-Sifre-12345";
    public const string PublicBaseUrl = "https://danisman.test.local";
    public const string KvkkVersion = "2026-10";

    // Testlerde sabit anahtarlar kullanılır; gerçek anahtarlar yalnızca .env dosyasında durur
    public static readonly byte[] EncryptionKey = [.. Enumerable.Range(1, 32).Select(i => (byte)i)];
    private const string JwtSigningKey = "testler-icin-imza-anahtari-en-az-32-karakter";

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public TestData Data => new(this);

    /// <summary>Okul öğrenci bilgi sistemi yerine geçen, içeriğini testlerin belirlediği sahte sistem.</summary>
    public FakeSchoolRegistry Registry { get; } = new();

    public Task InitializeAsync() => _database.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await _database.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _database.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", JwtSigningKey);
        builder.UseSetting("Encryption:Key", Convert.ToBase64String(EncryptionKey));
        builder.UseSetting("App:PublicBaseUrl", PublicBaseUrl);
        builder.UseSetting("Registration:KvkkConsentVersion", KvkkVersion);
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Seed:DemoData", "false");

        // E-postalar gönderilmez, kuyrukta kalır: testler bağlantıları kuyruktan okur
        builder.UseSetting("Email:Outbox:Enabled", "false");

        // Hız sınırı testleri kendi düşük sınırlı örneklerini açar; diğer testler takılmasın
        builder.UseSetting("RateLimiting:AuthPermitLimit", "100000");
        builder.UseSetting("RateLimiting:GlobalPermitLimitPerMinute", "100000");

        // Aktarım işleri arka planda değil, testlerde ProcessImportsAsync ile elle çalıştırılır
        builder.UseSetting("Imports:WorkerEnabled", "false");
        // Doğrulanmamış kayıt temizliği de testlerde elle çalıştırılır
        builder.UseSetting("Registration:CleanupWorkerEnabled", "false");
        builder.ConfigureTestServices(services => services.AddSingleton<ISchoolRegistryClient>(Registry));
    }

    /// <summary>Bekleyen aktarım işlerini (önizleme, uygulama) arka plan işleyicisi gibi sırayla çalıştırır.</summary>
    public async Task ProcessImportsAsync()
    {
        bool processed;
        do
        {
            await using var scope = Services.CreateAsyncScope();
            processed = await scope.ServiceProvider.GetRequiredService<StudentImportProcessor>().ProcessNextAsync(CancellationToken.None);
        }
        while (processed);
    }

    /// <summary>Cookie'leri otomatik yönetmeyen istemci: testler refresh token'ı açıkça gönderir.</summary>
    public HttpClient CreateApiClient() => CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    /// <summary>Kullanıcı adına giriş yapmış (Bearer token'lı) istemci.</summary>
    public async Task<HttpClient> CreateClientForAsync(TestUser user)
    {
        var client = CreateApiClient();
        var (login, _) = await AuthApi.LoginSuccessfullyAsync(client, user);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }

    /// <summary>Her çağrıda benzersiz e-postalı yeni bir kullanıcı açar (testler birbirini etkilemesin diye).</summary>
    public async Task<TestUser> CreateUserAsync(string role, bool mustChangePassword = false, bool isActive = true, bool emailConfirmed = true)
    {
        await using var scope = Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var email = $"{role}-{Guid.NewGuid():N}@test.local";
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = emailConfirmed,
            FullName = $"Test {role}",
            MustChangePassword = mustChangePassword,
            IsActive = isActive,
        };

        var created = await userManager.CreateAsync(user, DefaultPassword);
        Assert.True(created.Succeeded, string.Join(" ", created.Errors.Select(e => e.Description)));
        Assert.True((await userManager.AddToRoleAsync(user, role)).Succeeded);

        return new TestUser(user.Id, email, DefaultPassword);
    }

    public async Task<T> WithDbContextAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}

public sealed record TestUser(Guid Id, string Email, string Password);

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
