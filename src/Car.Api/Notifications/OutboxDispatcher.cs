using Car.Application.Abstractions;
using Car.Application.Notifications;
using Car.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Car.Api.Notifications;

public sealed class OutboxDispatcher(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<OutboxDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await DispatchOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Notification dispatch will retry.");
            }

            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }

    internal async Task DispatchOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarDbContext>();
        var email = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var teams = scope.ServiceProvider.GetRequiredService<ITeamsNotifier>();
        var now = clock.GetUtcNow();
        var batch = await db.NotificationOutbox
            .Where(item => item.SentAt == null && item.NextAttemptAt <= now && item.Attempts < 5)
            .OrderBy(item => item.NextAttemptAt)
            .Take(20)
            .ToListAsync(cancellationToken);

        foreach (var row in batch)
        {
            try
            {
                if (row.Channel == OutboxChannels.Teams)
                    await teams.PostAsync(new TeamsCard(row.EventType, row.PayloadJson), cancellationToken);
                else
                {
                    var (subject, html) = EmailBody.FromPayload(row.PayloadJson, row.EventType);
                    await email.SendAsync(new EmailMessage(row.Recipient, subject, html), cancellationToken);
                }
                row.SentAt = clock.GetUtcNow();
                row.LastError = null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                row.Attempts += 1;
                row.LastError = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
                row.NextAttemptAt = clock.GetUtcNow().AddMinutes(Math.Pow(2, row.Attempts));
                logger.LogWarning(ex, "Notification {Event} to {Recipient} was not sent.", row.EventType, row.Recipient);
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
