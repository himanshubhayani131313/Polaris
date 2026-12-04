using Car.Application.Abstractions;
using Car.Application.Notifications;
using Car.Domain.Cars;
using Car.Domain.Notifications;
using Car.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Car.Api.Notifications;

public sealed class ReminderRunner(CarDbContext db, INotificationRedirect redirect, CarLinks links, TimeProvider clock)
{
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var today = Today();
        var dueSoon = today.AddDays(3);
        var cars = await db.Cars.AsNoTracking()
            .Where(car => car.Status != CarStatus.Closed && car.Status != CarStatus.Cancelled && car.DueDate != null && car.OwnerId != null)
            .ToListAsync(cancellationToken);
        var users = await db.Users.AsNoTracking().ToDictionaryAsync(user => user.Id, user => user.Email, cancellationToken);
        var queued = 0;
        var overdueNumbers = new List<string>();

        foreach (var car in cars)
        {
            if (car.DueDate == dueSoon && car.OwnerId is Guid soonOwner && users.TryGetValue(soonOwner, out var soonEmail))
                queued += await QueueEmailAsync(car, soonEmail, "DueSoon", $"Due {dueSoon:yyyy-MM-dd}", $"DueSoon:{car.Id}:{soonEmail}:{dueSoon:yyyy-MM-dd}", cancellationToken);

            if (car.DueDate < today && car.OwnerId is Guid lateOwner && users.TryGetValue(lateOwner, out var lateEmail))
            {
                overdueNumbers.Add(car.Number);
                queued += await QueueEmailAsync(car, lateEmail, "Overdue", "Overdue", $"Overdue:{car.Id}:{lateEmail}:{today:yyyy-MM-dd}", cancellationToken);
                if (car.Severity is CarSeverity.High or CarSeverity.Critical && car.ApproverId is Guid approver && users.TryGetValue(approver, out var approverEmail))
                    queued += await QueueEmailAsync(car, approverEmail, "Overdue", "Overdue", $"Overdue:{car.Id}:{approverEmail}:{today:yyyy-MM-dd}", cancellationToken);
            }
        }

        if (overdueNumbers.Count > 0)
        {
            var listed = string.Join(", ", overdueNumbers.Order());
            if (listed.Length > 300)
                listed = listed[..300];
            queued += await QueueTeamsDigestAsync(today, listed, cancellationToken);
        }

        if (queued > 0)
            await db.SaveChangesAsync(cancellationToken);
        return queued;
    }

    private async Task<int> QueueEmailAsync(CorrectiveActionRequest car, string email, string eventType, string whatChanged, string dedupKey, CancellationToken cancellationToken)
    {
        if (await db.NotificationOutbox.AnyAsync(item => item.DedupKey == dedupKey, cancellationToken))
            return 0;
        var recipient = redirect.RedirectEmail(email) ?? email;
        db.NotificationOutbox.Add(Row(car, eventType, OutboxChannels.Email, recipient, dedupKey, whatChanged));
        return 1;
    }

    private async Task<int> QueueTeamsDigestAsync(DateOnly today, string numbers, CancellationToken cancellationToken)
    {
        var dedupKey = $"OverdueDigest:teams:{today:yyyy-MM-dd}";
        if (await db.NotificationOutbox.AnyAsync(item => item.DedupKey == dedupKey, cancellationToken))
            return 0;
        db.NotificationOutbox.Add(new NotificationOutboxEntry
        {
            Id = Guid.NewGuid(),
            EventType = "OverdueDigest",
            Channel = OutboxChannels.Teams,
            Recipient = "car-demo",
            PayloadJson = NotificationPayload.Create("OVERDUE", "Daily overdue digest", "High", "Open", today, numbers, links.OverdueList()),
            CreatedAt = clock.GetUtcNow(),
            NextAttemptAt = clock.GetUtcNow(),
            DedupKey = dedupKey
        });
        return 1;
    }

    private NotificationOutboxEntry Row(CorrectiveActionRequest car, string eventType, string channel, string recipient, string dedupKey, string whatChanged) =>
        new()
        {
            Id = Guid.NewGuid(),
            CarId = car.Id,
            EventType = eventType,
            Channel = channel,
            Recipient = recipient,
            PayloadJson = NotificationPayload.Create(car.Number, car.Title, car.Severity.ToString(), car.Status.ToString(), car.DueDate, whatChanged, links.Car(car.Id)),
            CreatedAt = clock.GetUtcNow(),
            NextAttemptAt = clock.GetUtcNow(),
            DedupKey = dedupKey
        };

    private DateOnly Today()
    {
        var local = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.Local);
        return DateOnly.FromDateTime(local.DateTime);
    }
}
