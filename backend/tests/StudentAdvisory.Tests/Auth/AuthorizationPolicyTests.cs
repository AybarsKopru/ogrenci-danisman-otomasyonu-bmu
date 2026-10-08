using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Auth;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Auth;

/// <summary>Rol politikalarının kime izin verip kimi reddettiğini doğrular (uygulamanın gerçek ayarlarıyla).</summary>
[Collection(ApiTestGroup.Name)]
public class AuthorizationPolicyTests(ApiFactory factory)
{
    [Theory]
    [InlineData(Policies.AdminOnly, Roles.Admin, true)]
    [InlineData(Policies.AdminOnly, Roles.SchoolOfficial, false)]
    [InlineData(Policies.AdminOnly, Roles.Advisor, false)]
    [InlineData(Policies.AdminOnly, Roles.Student, false)]
    [InlineData(Policies.ManageStudents, Roles.Admin, true)]
    [InlineData(Policies.ManageStudents, Roles.SchoolOfficial, true)]
    [InlineData(Policies.ManageStudents, Roles.Advisor, false)]
    [InlineData(Policies.ManageStudents, Roles.Student, false)]
    [InlineData(Policies.ViewStudents, Roles.Admin, true)]
    [InlineData(Policies.ViewStudents, Roles.SchoolOfficial, true)]
    [InlineData(Policies.ViewStudents, Roles.Advisor, true)]
    [InlineData(Policies.ViewStudents, Roles.Student, false)]
    [InlineData(Policies.AdvisorOnly, Roles.Advisor, true)]
    [InlineData(Policies.AdvisorOnly, Roles.Admin, false)]
    [InlineData(Policies.AdvisorOnly, Roles.Student, false)]
    [InlineData(Policies.StudentOnly, Roles.Student, true)]
    [InlineData(Policies.StudentOnly, Roles.Advisor, false)]
    public async Task Policy_AllowsOnlyExpectedRoles(string policy, string role, bool expected)
    {
        var result = await AuthorizeAsync(CreatePrincipal(role), policy);

        Assert.Equal(expected, result.Succeeded);
    }

    [Theory]
    [InlineData(Policies.AdminOnly, Roles.Admin)]
    [InlineData(Policies.ManageStudents, Roles.SchoolOfficial)]
    [InlineData(Policies.AdvisorOnly, Roles.Advisor)]
    [InlineData(Policies.StudentOnly, Roles.Student)]
    public async Task Policy_DeniesUserWhoMustChangePassword(string policy, string role)
    {
        var result = await AuthorizeAsync(CreatePrincipal(role, mustChangePassword: true), policy);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task DefaultPolicy_DeniesUserWhoMustChangePassword_ButPendingPolicyAllows()
    {
        var principal = CreatePrincipal(Roles.Advisor, mustChangePassword: true);
        await using var scope = factory.Services.CreateAsyncScope();
        var policyProvider = scope.ServiceProvider.GetRequiredService<IAuthorizationPolicyProvider>();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();

        var defaultResult = await authorization.AuthorizeAsync(principal, resource: null, await policyProvider.GetDefaultPolicyAsync());
        var pendingResult = await authorization.AuthorizeAsync(principal, Policies.AllowPendingPasswordChange);

        Assert.False(defaultResult.Succeeded);
        Assert.True(pendingResult.Succeeded);
    }

    [Fact]
    public async Task FallbackPolicy_DeniesAnonymousUser()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var policyProvider = scope.ServiceProvider.GetRequiredService<IAuthorizationPolicyProvider>();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var fallback = await policyProvider.GetFallbackPolicyAsync();

        Assert.NotNull(fallback);
        var result = await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), resource: null, fallback);
        Assert.False(result.Succeeded);
    }

    private async Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal principal, string policy)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        return await authorization.AuthorizeAsync(principal, policy);
    }

    private static ClaimsPrincipal CreatePrincipal(string role, bool mustChangePassword = false)
    {
        var claims = new List<Claim>
        {
            new(AppClaimTypes.Subject, Guid.NewGuid().ToString()),
            new(AppClaimTypes.Role, role),
        };
        if (mustChangePassword)
        {
            claims.Add(new Claim(AppClaimTypes.MustChangePassword, "true"));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test", AppClaimTypes.Name, AppClaimTypes.Role));
    }
}
