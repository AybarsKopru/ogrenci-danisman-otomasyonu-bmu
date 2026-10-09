using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace StudentAdvisory.Api.Http;

/// <summary>
/// OpenAPI (API sözleşmesi) ve Scalar (etkileşimli API dokümantasyonu). Frontend bu sözleşmeden tip güvenli
/// API istemcisi üretebilir. Dokümantasyon geliştirmede her zaman, diğer ortamlarda yalnızca Api:EnableDocs=true ise açılır.
/// </summary>
public static class OpenApiSetup
{
    public const string DocumentRoute = "/api/openapi/{documentName}.json";
    public const string DocsRoute = "/api/docs";

    public static IServiceCollection AddApiDocumentation(this IServiceCollection services)
    {
        services.AddOpenApi("v1", options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info = new OpenApiInfo
            {
                Title = "Öğrenci Danışman Sistemi API",
                Version = "v1",
                Description = "Hata yanıtları RFC 9457 Problem Details biçimindedir; 'code' alanı hatanın makine tarafından okunabilir kodudur.",
            };

            // Sunucu adresi isteğe göre değişir; belge her ortamda aynı olsun (frontend'deki kopyasıyla karşılaştırılır)
            document.Servers = [];

            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "POST /api/v1/auth/login yanıtındaki accessToken",
            };
            document.Security ??= [];
            document.Security.Add(new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] });
            return Task.CompletedTask;
        }));

        return services;
    }

    public static WebApplication MapApiDocumentation(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (!app.Environment.IsDevelopment() && !app.Configuration.GetValue<bool>("Api:EnableDocs"))
        {
            return app;
        }

        app.MapOpenApi(DocumentRoute).AllowAnonymous().DisableRateLimiting();
        app.MapScalarApiReference(DocsRoute, options => options
                .WithTitle("Öğrenci Danışman Sistemi API")
                .WithOpenApiRoutePattern(DocumentRoute))
            .AllowAnonymous()
            .DisableRateLimiting();
        return app;
    }
}
