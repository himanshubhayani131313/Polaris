using Car.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Car.Application.Reminders;

public sealed class ReminderService(
    IReminderItemRepository items,
    IUserRoleRepository userRoles,
    INotificationLogRepository notificationLog,
    IEmailSender emailSender,
    ILogger<ReminderService> logger,
    TimeProvider timeProvider)
{
    public async Task ProcessAsync(TimeZoneInfo plantTimeZone, CancellationToken cancellationToken)
    {
        var plantNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), plantTimeZone);
        var plantToday = DateOnly.FromDateTime(plantNow.Date);

        foreach (var item in await items.GetOpenItemsAsync(cancellationToken))
        {
            await ProcessDueSoonAsync(item, plantToday, cancellationToken);

            if (plantNow.Hour == 7 && plantNow.Minute == 0)
                await ProcessOverdueAsync(item, plantToday, cancellationToken);
        }
    }

    private async Task ProcessDueSoonAsync(ReminderItem item, DateOnly plantToday, CancellationToken cancellationToken)
    {
        if (item.DueDate is not { } dueDate || dueDate.AddDays(-3) != plantToday)
            return;

        foreach (var owner in await userRoles.GetUsersByRoleAsync(item.Id, RoleNames.Owner, cancellationToken))
        {
            if (!HasEmail(owner))
            {
                logger.LogWarning("Reminder due-soon skipped for item {ItemId}: Owner {UserId} has no email.", item.Id, owner.Id);
                continue;
            }

            var dedupKey = $"due-soon:{item.Id}:{owner.Id}";
            await SendOnceAsync(dedupKey, item, owner, "DueSoon", cancellationToken);
        }
    }

    private async Task ProcessOverdueAsync(ReminderItem item, DateOnly plantToday, CancellationToken cancellationToken)
    {
        if (item.DueDate is not { } dueDate || dueDate >= plantToday)
            return;

        var recipients = await userRoles.GetUsersByRoleAsync(item.Id, RoleNames.Owner, cancellationToken);
        await SendToRecipientsAsync(recipients, "Owner", item, plantToday, cancellationToken);

        if (item.Priority is ReminderPriority.High or ReminderPriority.Critical)
        {
            var approvers = await userRoles.GetUsersByRoleAsync(item.Id, RoleNames.Approver, cancellationToken);
            if (approvers.Count == 0)
                logger.LogWarning("Overdue reminder for high/critical item {ItemId}: no Approver was found.", item.Id);

            await SendToRecipientsAsync(approvers, "Approver", item, plantToday, cancellationToken);
        }
    }

    private async Task SendToRecipientsAsync(
        IReadOnlyList<ReminderUser> recipients,
        string roleName,
        ReminderItem item,
        DateOnly plantToday,
        CancellationToken cancellationToken)
    {
        foreach (var recipient in recipients)
        {
            if (!HasEmail(recipient))
            {
                logger.LogWarning("Overdue reminder skipped for item {ItemId}: {Role} {UserId} has no email.", item.Id, roleName, recipient.Id);
                continue;
            }

            var dedupKey = $"overdue:{item.Id}:{recipient.Id}:{plantToday:yyyy-MM-dd}";
            await SendOnceAsync(dedupKey, item, recipient, "Overdue", cancellationToken);
        }
    }

    private async Task SendOnceAsync(
        string dedupKey,
        ReminderItem item,
        ReminderUser recipient,
        string notificationType,
        CancellationToken cancellationToken)
    {
        if (await notificationLog.ExistsAsync(dedupKey, cancellationToken))
            return;

        var subject = notificationType == "DueSoon"
            ? $"Reminder: {item.Title} is due soon"
            : $"Overdue: {item.Title}";
        var body = notificationType == "DueSoon"
            ? $"<p>{item.Title} is due on {item.DueDate:yyyy-MM-dd}.</p>"
            : $"<p>{item.Title} was due on {item.DueDate:yyyy-MM-dd} and is still open.</p>";

        await emailSender.SendAsync(new EmailMessage(recipient.Email!, subject, body), cancellationToken);
        await notificationLog.AddAsync(dedupKey, item.Id.ToString(), recipient.Email!, notificationType, cancellationToken);
    }

    private static bool HasEmail(ReminderUser user) => !string.IsNullOrWhiteSpace(user.Email);
}
