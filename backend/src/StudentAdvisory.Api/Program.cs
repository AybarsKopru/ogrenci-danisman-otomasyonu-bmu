using System.Globalization;
using Serilog;
using StudentAdvisory.Api.Filters;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application;
using StudentAdvisory.Infrastructure;
using StudentAdvisory.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture));

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddApiSecurity();

builder.Services.AddControllers(options =>
{
    options.Filters.Add<ValidationFilter>();
    // Boş alanlar İngilizce otomatik mesajla değil, FluentValidation'ın Türkçe mesajlarıyla reddedilsin
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();

app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.MapControllers();
app.MapHealthChecks("/api/health").AllowAnonymous();

await app.RunAsync();

public partial class Program;
