using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using Serilog.Formatting.Compact;
using StudentAdvisory.Api.Filters;
using StudentAdvisory.Api.Http;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Infrastructure;
using StudentAdvisory.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Yanıtlarda "Server: Kestrel" başlığı gönderilmez (saldırgana sunucu yazılımı bilgisi verilmez)
// İstek gövdesi en fazla 1 MB: sistemde dosya yükleme yok, en büyük istek (5000 karakterlik not) birkaç on KB'tır.
// Varsayılan 30 MB sınırı, büyük gövdelerle sunucuyu yormaya açık kalırdı.
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 1024 * 1024;
});

// --- Loglama: geliştirmede okunabilir, diğer ortamlarda log toplama sistemleri için JSON ---
builder.Services.AddSerilog((services, logger) =>
{
    logger.ReadFrom.Configuration(builder.Configuration).ReadFrom.Services(services).Enrich.FromLogContext();
    if (builder.Environment.IsDevelopment())
    {
        logger.WriteTo.Console(formatProvider: CultureInfo.InvariantCulture);
    }
    else
    {
        logger.WriteTo.Console(new RenderedCompactJsonFormatter());
    }
});

// --- Katmanlar ---
builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddApiSecurity();
builder.Services.AddApiRateLimiting();
builder.Services.AddApiDocumentation();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddScoped<IAuditContext, HttpAuditContext>();

// --- HTTP / JSON ---
builder.Services.AddControllers(options =>
    {
        options.Filters.Add<ValidationFilter>();
        // Boş alanlar İngilizce otomatik mesajla değil, FluentValidation'ın Türkçe mesajlarıyla reddedilsin
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        // Sayılar yalnızca sayı olarak kabul edilir ("3" değil 3); API sözleşmesinde de tipler kesin görünür
        options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    })
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = ValidationFilter.InvalidModelStateResponse);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});

builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    // Çerçevenin ürettiği hatalar (401, 403, 404, 500...) da Türkçe başlık ve "code" alanıyla dönsün
    var status = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
    context.ProblemDetails.Title = ApiProblems.TitleFor(status);
    context.ProblemDetails.Extensions.TryAdd("code", ApiProblems.DefaultCodeFor(status));
    context.ProblemDetails.Extensions["traceId"] = ApiProblems.TraceId(context.HttpContext);
    if (status >= StatusCodes.Status500InternalServerError)
    {
        context.ProblemDetails.Detail = "İşlem sırasında beklenmeyen bir hata oluştu. Sorun devam ederse destek ekibine traceId değerini iletin.";
    }
});
builder.Services.AddExceptionHandler<KnownExceptionHandler>();

// Reverse proxy (nginx / Render) arkasında gerçek istemci IP'si ve https bilgisi
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    // API'ye yalnızca reverse proxy üzerinden ulaşılabildiği ortamlarda açılır (ReverseProxy:Enabled)
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// CORS: frontend ve API aynı adresten sunuluyorsa gerekmez; farklıysa yalnızca listelenen adreslere izin verilir
builder.Services.AddCors();
builder.Services.AddOptions<CorsOptions>().Configure<IConfiguration>((options, configuration) =>
{
    var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    options.AddPolicy("frontend", policy => policy
        .WithOrigins(origins)
        .AllowCredentials()
        .WithMethods("GET", "POST", "PUT", "DELETE")
        .WithHeaders("Content-Type", "Authorization")
        .WithExposedHeaders("X-Request-Id", "Retry-After"));
});

builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

// --- İstek hattı (sıra önemli) ---
if (app.Configuration.GetValue<bool>("ReverseProxy:Enabled"))
{
    app.UseForwardedHeaders();
}

// İstek logu en dışta: hata yakalayıcının ürettiği gerçek durum kodunu (409, 500...) yazsın
app.UseSerilogRequestLogging();
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // Beklenen hatalar (iş kuralı ihlali, eşzamanlı düzenleme) hata logu olarak yazılmasın; gerçek hatalar yazılsın
    SuppressDiagnosticsCallback = context => context.ExceptionHandledBy == ExceptionHandledType.ExceptionHandlerService,
});
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseCors("frontend");
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapApiDocumentation();
app.MapControllers();

// Sağlık kontrolleri: "live" uygulama ayakta mı, "ready" veritabanına bağlanabiliyor mu
app.MapHealthChecks("/api/health/live", new() { Predicate = _ => false }).AllowAnonymous().DisableRateLimiting();
app.MapHealthChecks("/api/health", new() { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous().DisableRateLimiting();

await app.RunAsync();

public partial class Program;
