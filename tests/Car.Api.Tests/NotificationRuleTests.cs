using Car.Api.Notifications;
using Car.Application.Abstractions;
using Car.Application.Notifications;
using Car.Domain.Notifications;
using Car.Infrastructure.Notifications;
using Car.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Car.Api.Tests;

public class NotificationRuleTests
{
    [Fact]
    public void Redirect_sends_every_message_to_the_test_mailbox()
    {
        var redirect = new ConfiguredNotificationRedirect("car-demo@acme.test");

        Assert.Equal("car-demo@acme.test", redirect.RedirectEmail("owner-a@acme.test"));
        Assert.Equal("car-demo@acme.test", redirect.RedirectEmail("approver-a@acme.test"));
    }

    [Fact]
    public void Payload_has_no_long_text_fields()
    {
        var json = NotificationPayload.Create("CAR-2026-0001", "Scratch", "High", "Open", new DateOnly(2026, 12, 11), "Opened", "http://localhost:4202/cars/1");

        Assert.DoesNotContain("description", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("rootCause", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("containment", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Dedup_key_is_unique()
    {
        var options = new DbContextOptionsBuilder<CarDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        using var db = new CarDbContext(options);
        var index = db.Model.FindEntityType(typeof(NotificationOutboxEntry))!
            .GetIndexes()
            .Single(item => item.Properties.Any(property => property.Name == nameof(NotificationOutboxEntry.DedupKey)));

        Assert.True(index.IsUnique);
    }

    [Fact]
    public async Task A_failed_send_does_not_drop_the_notification()
    {
        var database = Guid.NewGuid().ToString();
        var services = new ServiceCollection();
        services.AddDbContext<CarDbContext>(options => options.UseInMemoryDatabase(database));
        services.AddSingleton<IEmailSender, ThrowingEmailSender>();
        services.AddSingleton<ITeamsNotifier, QuietTeamsNotifier>();
        await using var provider = services.BuildServiceProvider();
        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CarDbContext>();
            db.NotificationOutbox.Add(new NotificationOutboxEntry
            {
                Id = Guid.NewGuid(),
                EventType = "Opened",
                Channel = "Email",
                Recipient = "car-demo@acme.test",
                PayloadJson = """{"carNumber":"CAR-2026-0001","title":"Scratch","severity":"High","status":"Open","whatChanged":"Opened","link":"http://localhost:4202/cars/1"}""",
                CreatedAt = DateTimeOffset.UtcNow,
                NextAttemptAt = DateTimeOffset.UtcNow.AddMinutes(-1),
                DedupKey = "Opened:test:owner-a@acme.test"
            });
            await db.SaveChangesAsync();
        }

        var dispatcher = new OutboxDispatcher(provider.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System, NullLogger<OutboxDispatcher>.Instance);
        await dispatcher.DispatchOnceAsync(CancellationToken.None);

        await using var check = provider.CreateAsyncScope();
        var row = await check.ServiceProvider.GetRequiredService<CarDbContext>().NotificationOutbox.SingleAsync();
        Assert.Null(row.SentAt);
        Assert.Equal(1, row.Attempts);
        Assert.False(string.IsNullOrWhiteSpace(row.LastError));
    }

    private sealed class ThrowingEmailSender : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The mailbox is down.");
    }

    private sealed class QuietTeamsNotifier : ITeamsNotifier
    {
        public Task PostAsync(TeamsCard card, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
