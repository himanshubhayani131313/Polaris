using Car.Application.Reminders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Car.Infrastructure.Reminders;

public sealed class ReminderBackgroundService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<ReminderBackgroundService> logger,
    TimeProvider timeProvider) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var configuredZone = configuration["Reminders:PlantTimeZone"];
        TimeZoneInfo plantTimeZone;
        try
        {
            plantTimeZone = PlantTimeZone.Resolve(configuredZone ?? "");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Reminder background service cannot start because Reminders:PlantTimeZone is invalid.");
            return;
        }

        await RunAsync(stoppingToken, plantTimeZone);
    }

    private async Task RunAsync(CancellationToken stoppingToken, TimeZoneInfo plantTimeZone)
    {
        try
        {
            await using var initialScope = scopeFactory.CreateAsyncScope();
            var initialService = initialScope.ServiceProvider.GetRequiredService<ReminderService>();
            await initialService.ProcessAsync(plantTimeZone, stoppingToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Initial reminder processing failed.");
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), timeProvider);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<ReminderService>();
                await service.ProcessAsync(plantTimeZone, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Reminder processing failed.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
