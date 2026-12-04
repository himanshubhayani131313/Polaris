namespace Car.Domain.Notifications;

public sealed class NotificationOutboxEntry
{
    public Guid Id { get; set; }
    public Guid? CarId { get; set; }
    public string EventType { get; set; } = "";
    public string Channel { get; set; } = "";
    public string Recipient { get; set; } = "";
    public string PayloadJson { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public string? LastError { get; set; }
    public string DedupKey { get; set; } = "";
}
