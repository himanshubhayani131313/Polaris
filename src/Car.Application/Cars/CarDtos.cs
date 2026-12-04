namespace Car.Application.Cars;

public sealed record CreateCarRequest(
    string Title,
    string Description,
    string Source,
    string Severity,
    string Plant,
    string? Line,
    string? PartNumber,
    Guid? OwnerId,
    Guid? ApproverId,
    DateOnly? DueDate);

public sealed record UpdateCarRequest(
    string? Title,
    string? Description,
    string? Source,
    string? Severity,
    string? Plant,
    string? Line,
    string? PartNumber,
    Guid? OwnerId,
    Guid? ApproverId,
    DateOnly? DueDate,
    string? ContainmentAction,
    string? RootCause,
    string? CorrectiveActionPlan,
    string? VerificationNotes,
    string RowVersion);

public sealed record TransitionCarRequest(
    string ToStatus,
    string? Comment,
    string? ContainmentAction,
    string? RootCause,
    string? CorrectiveActionPlan,
    string? VerificationNotes,
    string RowVersion);

public sealed record ReassignOwnerRequest(Guid OwnerId, string RowVersion);

public sealed record AddCommentRequest(string? Comment);

public sealed record CarListItem(
    Guid Id,
    string Number,
    string Title,
    string Status,
    string Severity,
    string Plant,
    string? PartNumber,
    Guid? OwnerId,
    string? OwnerName,
    Guid? ApproverId,
    string? ApproverName,
    DateOnly? DueDate,
    bool Overdue);

public sealed record CarHistoryItem(
    DateTimeOffset Timestamp,
    string Action,
    string? FromStatus,
    string? ToStatus,
    string? Field,
    string? OldValue,
    string? NewValue,
    string? Comment,
    string UserName);

public sealed record CarDetail(
    Guid Id,
    string Number,
    string Title,
    string Description,
    string Source,
    string Severity,
    string Plant,
    string? Line,
    string? PartNumber,
    Guid InitiatorId,
    string InitiatorName,
    Guid? OwnerId,
    string? OwnerName,
    Guid? ApproverId,
    string? ApproverName,
    DateOnly? DueDate,
    string? ContainmentAction,
    string? RootCause,
    string? CorrectiveActionPlan,
    string? VerificationNotes,
    string Status,
    bool Overdue,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ClosedAt,
    string RowVersion,
    IReadOnlyList<string> AllowedTransitions,
    IReadOnlyList<CarHistoryItem> History);

public sealed record CarSummary(
    IReadOnlyDictionary<string, int> ByStatus,
    IReadOnlyDictionary<string, int> BySeverity,
    int Overdue);

public sealed record PagedCars(IReadOnlyList<CarListItem> Items, int Page, int PageSize, int Total);
