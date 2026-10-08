using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace StudentAdvisory.Infrastructure.Identity;

/// <summary>
/// E-postayla gönderilen bağlantıların token sağlayıcıları. Her birinin ayrı geçerlilik süresi ve ayrı
/// şifreleme amacı vardır: bir türün token'ı diğerinde kullanılamaz. Token'lar kullanıcının güvenlik
/// damgasına bağlıdır; şifre değişince tüm eski bağlantılar geçersiz olur.
/// </summary>
public static class TokenProviderNames
{
    public const string PasswordReset = "PasswordReset";
    public const string EmailConfirmation = "EmailConfirmation";
    public const string Invitation = "Invitation";
    public const string InvitationPurpose = "AcceptInvitation";
}

public sealed class PasswordResetTokenProviderOptions : DataProtectionTokenProviderOptions
{
    public PasswordResetTokenProviderOptions()
    {
        Name = TokenProviderNames.PasswordReset;
        TokenLifespan = TimeSpan.FromHours(2);
    }
}

public sealed class EmailConfirmationTokenProviderOptions : DataProtectionTokenProviderOptions
{
    public EmailConfirmationTokenProviderOptions()
    {
        Name = TokenProviderNames.EmailConfirmation;
        TokenLifespan = TimeSpan.FromDays(3);
    }
}

public sealed class InvitationTokenProviderOptions : DataProtectionTokenProviderOptions
{
    public InvitationTokenProviderOptions()
    {
        Name = TokenProviderNames.Invitation;
        TokenLifespan = TimeSpan.FromDays(7);
    }
}

public sealed class PasswordResetTokenProvider(
    IDataProtectionProvider dataProtectionProvider,
    IOptions<PasswordResetTokenProviderOptions> options,
    ILogger<DataProtectorTokenProvider<ApplicationUser>> logger)
    : DataProtectorTokenProvider<ApplicationUser>(dataProtectionProvider, options, logger);

public sealed class EmailConfirmationTokenProvider(
    IDataProtectionProvider dataProtectionProvider,
    IOptions<EmailConfirmationTokenProviderOptions> options,
    ILogger<DataProtectorTokenProvider<ApplicationUser>> logger)
    : DataProtectorTokenProvider<ApplicationUser>(dataProtectionProvider, options, logger);

public sealed class InvitationTokenProvider(
    IDataProtectionProvider dataProtectionProvider,
    IOptions<InvitationTokenProviderOptions> options,
    ILogger<DataProtectorTokenProvider<ApplicationUser>> logger)
    : DataProtectorTokenProvider<ApplicationUser>(dataProtectionProvider, options, logger);
