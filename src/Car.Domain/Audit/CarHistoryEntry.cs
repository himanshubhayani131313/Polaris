namespace Car.Domain.Audit;

public sealed class CarHistoryEntry
{
    public Guid Id { get; set; }
    public Guid CarId { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public Guid UserId { get; set; }
    public string Action { get; set; } = "";
    public string? FromStatus { get; set; }
    public string? ToStatus { get; set; }
    public string? Field { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Comment { get; set; }
}
