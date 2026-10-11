using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StudentAdvisory.Application.SchoolRegistry;

namespace StudentAdvisory.Infrastructure.SchoolRegistry;

/// <summary>Okul sisteminden aktarım işlerini (önizleme, uygulama) arka planda yürütür.</summary>
public sealed partial class StudentImportWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<ImportOptions> options,
    TimeProvider timeProvider,
    ILogger<StudentImportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.WorkerEnabled)
        {
            LogDisabled(logger);
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.WorkerPollIntervalSeconds), timeProvider);
        do
        {
            try
            {
                // Sırada iş kaldıkça beklemeden devam et
                bool processed;
                do
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    processed = await scope.ServiceProvider.GetRequiredService<StudentImportProcessor>().ProcessNextAsync(stoppingToken);
                }
                while (processed && !stoppingToken.IsCancellationRequested);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                LogFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Aktarım işleyicisi kapalı (Imports:WorkerEnabled=false)")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Aktarım işleri işlenirken hata oluştu")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
