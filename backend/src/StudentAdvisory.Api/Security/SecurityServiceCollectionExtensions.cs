using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Infrastructure.Authentication;

namespace StudentAdvisory.Api.Security;

public static class SecurityServiceCollectionExtensions
{
    public static IServiceCollection AddApiSecurity(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = jwt.CreateSigningKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = AppClaimTypes.Name,
                    RoleClaimType = AppClaimTypes.Role,
                };
                bearer.Events = new JwtBearerEvents
                {
                    // İmzası geçerli token'ın hâlâ geçerli bir oturuma ait olduğunu her istekte doğrula:
                    // hesap pasifleşmiş veya şifre değişmişse token süresi dolmadan reddedilir.
                    OnTokenValidated = async context =>
                    {
                        var principal = context.Principal;
                        var sessions = context.HttpContext.RequestServices.GetRequiredService<SessionValidator>();
                        if (!Guid.TryParse(principal?.FindFirstValue(AppClaimTypes.Subject), out var userId)
                            || !await sessions.IsValidAsync(userId, principal.FindFirstValue(AppClaimTypes.SessionStamp), context.HttpContext.RequestAborted))
                        {
                            context.Fail("Oturum artık geçerli değil.");
                        }
                    },
                };
            });

        var passwordChanged = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireAssertion(context => !context.User.HasClaim(AppClaimTypes.MustChangePassword, "true"))
            .Build();

        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(passwordChanged)
            // [Authorize] eklenmeyi unutulan uç noktalar da varsayılan olarak korunur
            .SetFallbackPolicy(passwordChanged)
            .AddPolicy(Policies.AllowPendingPasswordChange, policy => policy.RequireAuthenticatedUser())
            .AddPolicy(Policies.AdminOnly, policy => policy.Combine(passwordChanged).RequireRole(Roles.Admin))
            .AddPolicy(Policies.ManageStudents, policy => policy.Combine(passwordChanged).RequireRole(Roles.Admin, Roles.SchoolOfficial))
            .AddPolicy(Policies.ViewStudents, policy => policy.Combine(passwordChanged).RequireRole(Roles.Admin, Roles.SchoolOfficial, Roles.Advisor))
            .AddPolicy(Policies.AdvisorOnly, policy => policy.Combine(passwordChanged).RequireRole(Roles.Advisor))
            .AddPolicy(Policies.StudentOnly, policy => policy.Combine(passwordChanged).RequireRole(Roles.Student));

        return services;
    }
}
