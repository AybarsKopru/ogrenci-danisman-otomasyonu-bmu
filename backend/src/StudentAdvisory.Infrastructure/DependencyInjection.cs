using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Infrastructure.Authentication;
using StudentAdvisory.Infrastructure.Identity;
using StudentAdvisory.Infrastructure.Persistence;
using StudentAdvisory.Infrastructure.Persistence.Seeding;
using StudentAdvisory.Infrastructure.Security;

namespace StudentAdvisory.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        // Ayarlar uygulama açılırken doğrulanır: eksik/zayıf anahtarla uygulama hiç başlamaz
        services.AddOptions<EncryptionOptions>()
            .BindConfiguration(EncryptionOptions.SectionName)
            .Validate(o => EncryptionOptions.IsValidKey(o.Key), "Encryption:Key 32 baytlık base64 bir anahtar olmalı (üretmek için: openssl rand -base64 32).")
            .ValidateOnStart();

        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .Validate(o => o.SigningKey.Length >= 32, "Jwt:SigningKey en az 32 karakter olmalı.")
            .Validate(o => o.AccessTokenMinutes is > 0 and <= 60, "Jwt:AccessTokenMinutes 1-60 arasında olmalı.")
            .Validate(o => o.RefreshTokenDays is > 0 and <= 30, "Jwt:RefreshTokenDays 1-30 arasında olmalı.")
            .ValidateOnStart();

        services.AddOptions<SeedOptions>().BindConfiguration(SeedOptions.SectionName);

        services.AddSingleton<IFieldEncryptor>(sp =>
            new AesGcmFieldEncryptor(sp.GetRequiredService<IOptions<EncryptionOptions>>().Value.GetKeyBytes()));

        services.AddSingleton<TimestampInterceptor>();
        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("ConnectionStrings:Default tanımlı değil.");
            }

            options.UseNpgsql(connectionString).AddInterceptors(sp.GetRequiredService<TimestampInterceptor>());
        });

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;

                options.Password.RequiredLength = 10;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;

                // Art arda 5 yanlış şifrede hesap 15 dakika kilitlenir
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddErrorDescriber<TurkishIdentityErrorDescriber>();

        services.AddSingleton<TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<DatabaseInitializer>();

        return services;
    }

    /// <summary>Migration'ları uygular ve başlangıç verisini yükler.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync(cancellationToken);
    }
}
