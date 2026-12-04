namespace Car.Application.Reminders;

public sealed record ReminderItem(
    Guid Id,
    string Title,
    DateOnly? DueDate,
    string Status,
    ReminderPriority Priority);

public enum ReminderPriority
{
    Low,
    Medium,
    High,
    Critical
}

public sealed record ReminderUser(Guid Id, string Name, string? Email);

public static class RoleNames
{
    public const string Owner = "Owner";
    public const string Approver = "Approver";
}

public interface IReminderItemRepository
{
    Task<IReadOnlyList<ReminderItem>> GetOpenItemsAsync(CancellationToken cancellationToken);
}

public interface IUserRoleRepository
{
    Task<IReadOnlyList<ReminderUser>> GetUsersByRoleAsync(Guid itemId, string roleName, CancellationToken cancellationToken);
}

public interface INotificationLogRepository
{
    Task<bool> ExistsAsync(string dedupKey, CancellationToken cancellationToken);
    Task AddAsync(string dedupKey, string itemId, string recipient, string notificationType, CancellationToken cancellationToken);
}
