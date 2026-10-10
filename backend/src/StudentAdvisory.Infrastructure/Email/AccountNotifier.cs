using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Registration;
using StudentAdvisory.Infrastructure.Identity;
using StudentAdvisory.Infrastructure.Persistence;

namespace StudentAdvisory.Infrastructure.Email;

/// <summary>
/// Hesap e-postalarını hazırlayıp kuyruğa ekler. Bağlantılar frontend sayfalarına gider; token'lar
/// URL'de güvenle taşınabilsin diye Base64Url ile kodlanır.
/// </summary>
public sealed class AccountNotifier(
    UserManager<ApplicationUser> userManager,
    AppDbContext db,
    IOptions<AppOptions> appOptions,
    IOptions<RegistrationOptions> registrationOptions,
    TimeProvider timeProvider) : IAccountNotifier
{
    public async Task QueueEmailConfirmationAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await GetUserAsync(userId);
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        Enqueue(user.Email!, EmailTemplates.EmailConfirmation(AppName, user.FullName, Link("eposta-dogrula", user.Id, token), registrationOptions.Value.UnconfirmedRetentionDays));
    }

    public async Task QueueInvitationAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await GetUserAsync(userId);
        var token = await userManager.GenerateUserTokenAsync(user, TokenProviderNames.Invitation, TokenProviderNames.InvitationPurpose);
        Enqueue(user.Email!, EmailTemplates.Invitation(AppName, user.FullName, Link("davet", user.Id, token)));
    }

    public async Task QueuePasswordResetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await GetUserAsync(userId);
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        Enqueue(user.Email!, EmailTemplates.PasswordReset(AppName, user.FullName, Link("sifre-sifirla", user.Id, token)));
    }

    public void QueueRegistrationApproved(string email, string fullName) =>
        Enqueue(email, EmailTemplates.RegistrationApproved(AppName, fullName, LoginLink));

    public void QueueRegistrationRejected(string email, string fullName, string reason) =>
        Enqueue(email, EmailTemplates.RegistrationRejected(AppName, fullName, reason, LoginLink));

    public void QueueAdvisorAssigned(string studentEmail, string studentName, string advisorName) =>
        Enqueue(studentEmail, EmailTemplates.AdvisorAssigned(AppName, studentName, advisorName, LoginLink));

    /// <summary>E-postadaki bağlantıdan gelen token'ı çözer; bozuksa null döner.</summary>
    public static string? DecodeToken(string encoded)
    {
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encoded));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private string AppName => appOptions.Value.Name;

    private string BaseUrl => appOptions.Value.PublicBaseUrl.TrimEnd('/');

    private string LoginLink => $"{BaseUrl}/giris";

    private string Link(string page, Guid userId, string token)
    {
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        return $"{BaseUrl}/{page}?userId={userId}&token={encodedToken}";
    }

    private async Task<ApplicationUser> GetUserAsync(Guid userId) =>
        await userManager.FindByIdAsync(userId.ToString())
        ?? throw new InvalidOperationException($"Kullanıcı {userId} bulunamadı.");

    private void Enqueue(string to, EmailContent content) =>
        db.OutboxEmails.Add(new OutboxEmail(to, content.Subject, content.HtmlBody, content.TextBody, timeProvider.GetUtcNow()));
}
