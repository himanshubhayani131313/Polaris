namespace Car.Domain.Cars;

public sealed class CorrectiveActionRequest
{
    public Guid Id { get; set; }
    public string Number { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public CarSource Source { get; set; }
    public CarSeverity Severity { get; set; }
    public string Plant { get; set; } = "";
    public string? Line { get; set; }
    public string? PartNumber { get; set; }
    public Guid InitiatorId { get; set; }
    public Guid? OwnerId { get; set; }
    public Guid? ApproverId { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? ContainmentAction { get; set; }
    public string? RootCause { get; set; }
    public string? CorrectiveActionPlan { get; set; }
    public string? VerificationNotes { get; set; }
    public CarStatus Status { get; set; } = CarStatus.Draft;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
