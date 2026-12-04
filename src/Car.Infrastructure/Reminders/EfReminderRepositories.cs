using Car.Application.Reminders;
using Car.Infrastructure.Persistence;

namespace Car.Infrastructure.Reminders;

public sealed class EfReminderItemRepository(CarDbContext db) : IReminderItemRepository
{
    public Task<IReadOnlyList<ReminderItem>> GetOpenItemsAsync(CancellationToken cancellationToken)
    {
        // TODO: Replace this stub with:
        // db.Cars.AsNoTracking()
        //   .Where(x => x.Status != CarStatus.Draft
        //       && x.Status != CarStatus.Closed
        //       && x.Status != CarStatus.Cancelled)
        //   .Select(x => new ReminderItem(x.Id, x.Title, x.DueDate,
        //       x.Status.ToString(), (ReminderPriority)x.Severity))
        //   .ToListAsync(cancellationToken)
        return Task.FromResult<IReadOnlyList<ReminderItem>>([]);
    }
}

public sealed class EfUserRoleRepository(CarDbContext db) : IUserRoleRepository
{
    public Task<IReadOnlyList<ReminderUser>> GetUsersByRoleAsync(Guid itemId, string roleName, CancellationToken cancellationToken)
    {
        // TODO: Replace this stub with the item role assignment query:
        // var item = await db.Cars.AsNoTracking().FirstOr...
        // var userId = roleName == RoleNames.Owner ? item.OwnerId
        //             : roleName == RoleNames.Approver ? item.ApproverId : null;
        // db.Users.AsNoTracking().Where(x => x.Id == userId)
        //   .Select(x => new ReminderUser(x.Id, x.DisplayName, x.Email))
        //   .ToListAsync(cancellationToken)
        // The future item-user-role join should filter by ItemId and RoleId/role name.
        return Task.FromResult<IReadOnlyList<ReminderUser>>([]);
    }
}

public sealed class EfNotificationLogRepository(CarDbContext db) : INotificationLogRepository
{
    public Task<bool> ExistsAsync(string dedupKey, CancellationToken cancellationToken)
    {
        // TODO: return db.NotificationOutbox.AnyAsync(x =>
        //     x.Channel == OutboxChannels.Email && x.DedupKey == dedupKey,
        //     cancellationToken)
        return Task.FromResult(false);
    }

    public Task AddAsync(string dedupKey, string itemId, string recipient, string notificationType, CancellationToken cancellationToken)
    {
        // TODO: Add an NotificationOutboxEntry and SaveChangesAsync.
        return Task.CompletedTask;
    }
}
