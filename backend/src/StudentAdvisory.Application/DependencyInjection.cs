using System.Globalization;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StudentAdvisory.Application.Advisors;
using StudentAdvisory.Application.Organization;
using StudentAdvisory.Application.Registration;
using StudentAdvisory.Application.Students;

namespace StudentAdvisory.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Doğrulama hata mesajları Türkçe olsun
        ValidatorOptions.Global.LanguageManager.Culture = CultureInfo.GetCultureInfo("tr");

        // Bir alanda ilk kural başarısız olunca o alanın diğer kuralları denetlenmez (ör. boş e-posta için tek mesaj)
        ValidatorOptions.Global.DefaultRuleLevelCascadeMode = CascadeMode.Stop;

        services.TryAddSingleton(TimeProvider.System);
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<OrganizationService>();
        services.AddScoped<RegistrationService>();
        services.AddSingleton<PrivacyNoticeProvider>();
        services.AddScoped<StudentService>();
        services.AddScoped<MyStudentService>();
        services.AddScoped<AssignmentService>();
        services.AddScoped<AdvisorService>();

        return services;
    }
}
