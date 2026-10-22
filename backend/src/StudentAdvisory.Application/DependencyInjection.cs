using System.Globalization;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StudentAdvisory.Application.Admin;
using StudentAdvisory.Application.Advisors;
using StudentAdvisory.Application.Exports;
using StudentAdvisory.Application.Notes;
using StudentAdvisory.Application.Organization;
using StudentAdvisory.Application.Registration;
using StudentAdvisory.Application.SchoolRegistry;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Application.Trash;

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
        services.AddScoped<NoteService>();
        services.AddScoped<StudentExportService>();
        services.AddScoped<StudentImportService>();
        services.AddScoped<StudentImportPlanner>();
        services.AddScoped<StudentImportProcessor>();
        services.AddScoped<StudentImportRowApplier>();
        services.AddScoped<DashboardService>();
        services.AddScoped<AuditLogService>();
        services.AddScoped<TrashService>();

        return services;
    }
}
