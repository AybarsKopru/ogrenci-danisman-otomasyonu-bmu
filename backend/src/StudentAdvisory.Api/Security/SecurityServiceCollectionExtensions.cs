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
            .AddPolicy(Policies.AdvisorOnly, policy => policy.Combine(passwordChanged).RequireRole(Roles.Advisor))
            .AddPolicy(Policies.StudentOnly, policy => policy.Combine(passwordChanged).RequireRole(Roles.Student));

        return services;
    }
}
