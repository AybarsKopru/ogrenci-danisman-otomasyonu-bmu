using System.Globalization;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace StudentAdvisory.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Doğrulama hata mesajları Türkçe olsun
        ValidatorOptions.Global.LanguageManager.Culture = CultureInfo.GetCultureInfo("tr");

        // Bir alanda ilk kural başarısız olunca o alanın diğer kuralları denetlenmez (ör. boş e-posta için tek mesaj)
        ValidatorOptions.Global.DefaultRuleLevelCascadeMode = CascadeMode.Stop;

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        return services;
    }
}
