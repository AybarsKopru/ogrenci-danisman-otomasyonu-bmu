using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using StudentAdvisory.Application.Admin;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Exports;
using StudentAdvisory.Application.Registration;
using StudentAdvisory.Application.SchoolRegistry;
using StudentAdvisory.Application.Users;
using StudentAdvisory.Infrastructure.Auditing;
using StudentAdvisory.Infrastructure.Authentication;
using StudentAdvisory.Infrastructure.Email;
using StudentAdvisory.Infrastructure.Exports;
using StudentAdvisory.Infrastructure.Identity;
using StudentAdvisory.Infrastructure.Persistence;
using StudentAdvisory.Infrastructure.Persistence.Seeding;
using StudentAdvisory.Infrastructure.SchoolRegistry;
using StudentAdvisory.Infrastructure.Security;

namespace StudentAdvisory.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddMemoryCache();

        AddOptions(services);

        // --- Şifreleme ve veritabanı ---
        services.AddSingleton<IFieldEncryptor>(sp =>
            new AesGcmFieldEncryptor(sp.GetRequiredService<IOptions<EncryptionOptions>>().Value.GetKeyBytes()));
        services.AddSingleton<INationalIdIndex>(sp =>
            new NationalIdIndex(sp.GetRequiredService<IOptions<EncryptionOptions>>().Value.GetKeyBytes()));

        services.AddSingleton<TimestampInterceptor>();
        services.AddSingleton<NationalIdIndexInterceptor>();
        services.AddSingleton<AuditInterceptor>();
        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("ConnectionStrings:Default tanımlı değil.");
            }

            // Sıra önemli: log yakalayıcı en sonda çalışır, böylece diğerlerinin doldurduğu son değerleri görür
            options.UseNpgsql(connectionString)
                .AddInterceptors(
                    sp.GetRequiredService<TimestampInterceptor>(),
                    sp.GetRequiredService<NationalIdIndexInterceptor>(),
                    sp.GetRequiredService<AuditInterceptor>());
        });
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IAuditLog, AuditLogWriter>();

        // Davet / şifre sıfırlama bağlantılarını imzalayan anahtarlar veritabanında saklanır:
        // uygulama yeniden başlasa veya yeni sürüm yayınlansa da gönderilmiş bağlantılar geçerli kalır.
        // Anahtarlar veritabanına şifreli yazılır (veritabanı kopyasıyla sahte bağlantı üretilemesin).
        services.AddDataProtection()
            .SetApplicationName("StudentAdvisory")
            .PersistKeysToDbContext<AppDbContext>();
        services.AddOptions<KeyManagementOptions>()
            .Configure<IOptions<EncryptionOptions>>((options, encryption) =>
                options.XmlEncryptor = new AesGcmXmlEncryptor(encryption.Value.GetKeyBytes()));

        // --- Kimlik (ASP.NET Core Identity) ---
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

                options.Tokens.PasswordResetTokenProvider = TokenProviderNames.PasswordReset;
                options.Tokens.EmailConfirmationTokenProvider = TokenProviderNames.EmailConfirmation;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddErrorDescriber<TurkishIdentityErrorDescriber>()
            .AddTokenProvider<PasswordResetTokenProvider>(TokenProviderNames.PasswordReset)
            .AddTokenProvider<EmailConfirmationTokenProvider>(TokenProviderNames.EmailConfirmation)
            .AddTokenProvider<InvitationTokenProvider>(TokenProviderNames.Invitation);

        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<SessionValidator>();
        services.AddSingleton<TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<UnconfirmedRegistrationCleaner>();
        services.AddHostedService<UnconfirmedRegistrationCleanupWorker>();

        // --- E-posta (outbox + arka plan gönderimi) ---
        services.AddScoped<IAccountNotifier, AccountNotifier>();
        // Gönderim yolu ayardan seçilir (Email:Provider): yerelde SMTP (Mailpit), canlıda Brevo HTTP API'si
        services.AddScoped<SmtpEmailSender>();
        services.AddHttpClient<BrevoEmailSender>((sp, client) =>
        {
            var brevo = sp.GetRequiredService<IOptions<EmailOptions>>().Value.Brevo;
            client.BaseAddress = brevo.BaseUrl;
            client.Timeout = TimeSpan.FromSeconds(brevo.TimeoutSeconds);
        });
        services.AddScoped<IEmailSender>(sp => sp.GetRequiredService<IOptions<EmailOptions>>().Value.Provider switch
        {
            EmailProvider.Brevo => sp.GetRequiredService<BrevoEmailSender>(),
            _ => sp.GetRequiredService<SmtpEmailSender>(),
        });
        services.AddScoped<EmailOutboxDispatcher>();
        services.AddHostedService<EmailOutboxWorker>();

        // --- Okul öğrenci bilgi sistemi bağlantısı ve aktarım işleyicisi ---
        // Şimdilik deneme verisi; okulun API'si bağlanınca SchoolRegistry:Provider ile HTTP uygulaması seçilecek
        services.AddSingleton<ISchoolRegistryClient, MockSchoolRegistryClient>();
        services.AddHostedService<StudentImportWorker>();

        // --- Dışa aktarma (Excel / PDF) ---
        services.AddSingleton<IStudentExportRenderer, StudentExportRenderer>();
        services.AddSingleton<IAuditLogExportRenderer, AuditLogExportRenderer>();

        services.AddScoped<DatabaseInitializer>();
        return services;
    }

    /// <summary>Migration'ları uygular ve başlangıç verisini yükler.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync(cancellationToken);
    }

    private static void AddOptions(IServiceCollection services)
    {
        // Ayarlar uygulama açılırken doğrulanır: eksik/hatalı ayarla uygulama hiç başlamaz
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

        services.AddOptions<AppOptions>()
            .BindConfiguration(AppOptions.SectionName)
            .Validate(o => AppOptions.IsValidBaseUrl(o.PublicBaseUrl), "App:PublicBaseUrl geçerli bir adres olmalı (ör. https://danisman.okul.edu.tr).")
            .ValidateOnStart();

        services.AddOptions<EmailOptions>()
            .BindConfiguration(EmailOptions.SectionName)
            .Validate(o => !string.IsNullOrWhiteSpace(o.FromAddress), "Email:FromAddress tanımlı olmalı.")
            .Validate(o => Enum.IsDefined(o.Provider), "Email:Provider 'Smtp' veya 'Brevo' olmalı.")
            .Validate(o => o.Provider != EmailProvider.Smtp || !string.IsNullOrWhiteSpace(o.Smtp.Host), "Email:Smtp:Host tanımlı olmalı.")
            .Validate(
                o => o.Provider != EmailProvider.Brevo || (!string.IsNullOrWhiteSpace(o.Brevo.ApiKey) && o.Brevo.BaseUrl is { Scheme: "https" } && o.Brevo.TimeoutSeconds > 0),
                "Email:Provider=Brevo için Email:Brevo:ApiKey tanımlı, Email:Brevo:BaseUrl https olmalı.")
            .Validate(o => o.Outbox.PollIntervalSeconds > 0 && o.Outbox.BatchSize > 0, "Email:Outbox ayarları pozitif olmalı.")
            .ValidateOnStart();

        services.AddOptions<RegistrationOptions>()
            .BindConfiguration(RegistrationOptions.SectionName)
            .Validate(o => !string.IsNullOrWhiteSpace(o.KvkkConsentVersion), "Registration:KvkkConsentVersion tanımlı olmalı.")
            .Validate(
                o => o.UnconfirmedRetentionDays >= 3 && o.CleanupIntervalMinutes > 0,
                "Registration:UnconfirmedRetentionDays en az 3 olmalı (e-posta doğrulama bağlantısı 3 gün geçerli), CleanupIntervalMinutes pozitif olmalı.")
            .ValidateOnStart();

        services.AddOptions<SeedOptions>().BindConfiguration(SeedOptions.SectionName);

        services.AddOptions<SchoolRegistryOptions>()
            .BindConfiguration(SchoolRegistryOptions.SectionName)
            .Validate(o => Enum.IsDefined(o.Provider), "SchoolRegistry:Provider geçersiz. Şu an yalnızca 'Mock' (deneme verisi) destekleniyor.")
            .ValidateOnStart();

        services.AddOptions<ImportOptions>()
            .BindConfiguration(ImportOptions.SectionName)
            .Validate(o => o.ReviewWindowMinutes > 0 && o.MaxRows > 0 && o.WorkerPollIntervalSeconds > 0, "Imports ayarları pozitif olmalı.")
            .ValidateOnStart();

        services.AddOptions<ExportOptions>()
            .BindConfiguration(ExportOptions.SectionName)
            .Validate(o => o.MaxRows > 0, "Export:MaxRows pozitif olmalı.")
            .ValidateOnStart();

        services.Configure<PasswordResetTokenProviderOptions>(_ => { });
        services.Configure<EmailConfirmationTokenProviderOptions>(_ => { });
        services.Configure<InvitationTokenProviderOptions>(_ => { });
    }
}
