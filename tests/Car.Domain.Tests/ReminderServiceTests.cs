using Car.Application.Abstractions;
using Car.Application.Reminders;
using Microsoft.Extensions.Logging.Abstractions;

namespace Car.Domain.Tests;

public sealed class ReminderServiceTests
{
    [Fact]
    public async Task DueSoon_IsSentOncePerOwner()
    {
        var itemId = Guid.NewGuid();
        var today = new DateOnly(2026, 12, 4);
        var items = new SingleItemRepository(new ReminderItem(itemId, "Due soon", today.AddDays(3), "Open", ReminderPriority.Medium));
        var roles = new RoleRepository(ownerEmail: "owner@test.local");
        var log = new NotificationLogRepository();
        var email = new RecordingEmailSender();
        var service = CreateService(items, roles, log, email, new DateTimeOffset(2026, 12, 4, 1, 0, 0, TimeSpan.Zero));
        var ist = PlantTimeZone.Resolve("India Standard Time");

        await service.ProcessAsync(ist, CancellationToken.None);
        await service.ProcessAsync(ist, CancellationToken.None);

        Assert.Single(email.Messages);
    }

    [Fact]
    public async Task Overdue_HighPriority_SendsToOwnerAndApproverOncePerDay()
    {
        var itemId = Guid.NewGuid();
        var today = new DateOnly(2026, 12, 4);
        var items = new SingleItemRepository(new ReminderItem(itemId, "Overdue", today.AddDays(-1), "Open", ReminderPriority.Critical));
        var roles = new RoleRepository(ownerEmail: "owner@test.local", approverEmail: "approver@test.local");
        var log = new NotificationLogRepository();
        var email = new RecordingEmailSender();
        var service = CreateService(items, roles, log, email, new DateTimeOffset(2026, 12, 4, 1, 30, 0, TimeSpan.Zero));
        var ist = PlantTimeZone.Resolve("India Standard Time");

        await service.ProcessAsync(ist, CancellationToken.None);
        await service.ProcessAsync(ist, CancellationToken.None);

        Assert.Equal(2, email.Messages.Count);
    }

    [Fact]
    public async Task Overdue_WithoutOwnerEmail_SkipsEmail()
    {
        var today = new DateOnly(2026, 12, 4);
        var items = new SingleItemRepository(new ReminderItem(Guid.NewGuid(), "Overdue", today.AddDays(-1), "Open", ReminderPriority.Low));
        var roles = new RoleRepository(ownerEmail: null);
        var log = new NotificationLogRepository();
        var email = new RecordingEmailSender();
        var service = CreateService(items, roles, log, email, new DateTimeOffset(2026, 12, 4, 1, 30, 0, TimeSpan.Zero));

        await service.ProcessAsync(PlantTimeZone.Resolve("India Standard Time"), CancellationToken.None);

        Assert.Empty(email.Messages);
    }

    private static ReminderService CreateService(
        IReminderItemRepository items,
        IUserRoleRepository roles,
        INotificationLogRepository log,
        IEmailSender email,
        DateTimeOffset now) =>
        new(items, roles, log, email, NullLogger<ReminderService>.Instance, new FixedTimeProvider(now));

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class SingleItemRepository(ReminderItem item) : IReminderItemRepository
    {
        public Task<IReadOnlyList<ReminderItem>> GetOpenItemsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ReminderItem>>([item]);
    }

    private sealed class RoleRepository(string? ownerEmail, string? approverEmail = null) : IUserRoleRepository
    {
        public Task<IReadOnlyList<ReminderUser>> GetUsersByRoleAsync(Guid itemId, string roleName, CancellationToken cancellationToken)
        {
            IReadOnlyList<ReminderUser> users =
                roleName == RoleNames.Owner && ownerEmail is not null
                    ? [new ReminderUser(Guid.Parse("10000000-0000-0000-0000-000000000001"), "Owner", ownerEmail)]
                    : roleName == RoleNames.Approver && approverEmail is not null
                        ? [new ReminderUser(Guid.Parse("10000000-0000-0000-0000-000000000002"), "Approver", approverEmail)]
                        : [];
            return Task.FromResult(users);
        }
    }

    private sealed class NotificationLogRepository : INotificationLogRepository
    {
        private readonly HashSet<string> _keys = [];

        public Task<bool> ExistsAsync(string dedupKey, CancellationToken cancellationToken) =>
            Task.FromResult(_keys.Contains(dedupKey));

        public Task AddAsync(string dedupKey, string itemId, string recipient, string notificationType, CancellationToken cancellationToken)
        {
            _keys.Add(dedupKey);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public List<EmailMessage> Messages { get; } = [];

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }
    }
}
