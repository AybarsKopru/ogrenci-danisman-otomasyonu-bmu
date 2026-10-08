using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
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

    // Testlerde sabit anahtarlar kullanılır; gerçek anahtarlar yalnızca .env dosyasında durur
    public static readonly byte[] EncryptionKey = [.. Enumerable.Range(1, 32).Select(i => (byte)i)];
    private const string JwtSigningKey = "testler-icin-imza-anahtari-en-az-32-karakter";

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17-alpine").Build();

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
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Seed:DemoData", "false");
    }

    /// <summary>Cookie'leri otomatik yönetmeyen istemci: testler refresh token'ı açıkça gönderir.</summary>
    public HttpClient CreateApiClient() => CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    /// <summary>Her çağrıda benzersiz e-postalı yeni bir kullanıcı açar (testler birbirini etkilemesin diye).</summary>
    public async Task<TestUser> CreateUserAsync(string role, bool mustChangePassword = false, bool isActive = true)
    {
        await using var scope = Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var email = $"{role}-{Guid.NewGuid():N}@test.local";
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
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
