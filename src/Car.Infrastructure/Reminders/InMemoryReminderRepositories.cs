using Car.Application.Reminders;
using Microsoft.Extensions.Configuration;

namespace Car.Infrastructure.Reminders;

public sealed class InMemoryReminderItemRepository : IReminderItemRepository
{
    private readonly IReadOnlyList<ReminderItem> _items;

    public InMemoryReminderItemRepository(IConfiguration configuration, TimeProvider timeProvider)
    {
        var plantTimeZone = PlantTimeZone.Resolve(configuration["Reminders:PlantTimeZone"] ?? "");
        var plantNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), plantTimeZone);
        var today = DateOnly.FromDateTime(plantNow.Date);
        _items =
        [
            new ReminderItem(Guid.Parse("00000000-0000-0000-0000-000000000001"), "Demo due soon", today.AddDays(3), "Open", ReminderPriority.Medium),
            new ReminderItem(Guid.Parse("00000000-0000-0000-0000-000000000002"), "Demo overdue critical", today.AddDays(-1), "Open", ReminderPriority.Critical),
            new ReminderItem(Guid.Parse("00000000-0000-0000-0000-000000000003"), "Demo closed (no reminder)", today.AddDays(-2), "Closed", ReminderPriority.High)
        ];
    }

    public Task<IReadOnlyList<ReminderItem>> GetOpenItemsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ReminderItem>>(_items.Where(IsOpen).ToList());

    private static bool IsOpen(ReminderItem item) =>
        item.Status is not ("Draft" or "Closed" or "Cancelled");
}

public sealed class InMemoryUserRoleRepository : IUserRoleRepository
{
    private static readonly ReminderUser Owner =
        new(Guid.NewGuid(), "Owner A", "sukumard1503@gmail.com");
    private static readonly ReminderUser Approver =
        new(Guid.NewGuid(), "Approver A", "approver-a@acme.test");

    public Task<IReadOnlyList<ReminderUser>> GetUsersByRoleAsync(Guid itemId, string roleName, CancellationToken cancellationToken)
    {
        IReadOnlyList<ReminderUser> users = roleName switch
        {
            RoleNames.Owner => [Owner],
            RoleNames.Approver => [Approver],
            _ => []
        };
        return Task.FromResult(users);
    }
}

public sealed class InMemoryNotificationLogRepository : INotificationLogRepository
{
    private readonly object _gate = new();
    private readonly HashSet<string> _keys = [];

    public Task<bool> ExistsAsync(string dedupKey, CancellationToken cancellationToken)
    {
        lock (_gate)
            return Task.FromResult(_keys.Contains(dedupKey));
    }

    public Task AddAsync(string dedupKey, string itemId, string recipient, string notificationType, CancellationToken cancellationToken)
    {
        lock (_gate)
            _keys.Add(dedupKey);
        return Task.CompletedTask;
    }
}
