namespace Car.Domain.Cars;

public sealed record Actor(Guid UserId, bool IsInitiator, bool IsOwner, bool IsApprover)
{
    public bool HasInitiatorRights => IsInitiator || IsOwner || IsApprover;
    public bool HasOwnerRights => IsOwner || IsApprover;
}

public sealed record TransitionCommand(
    CarStatus To,
    string? Comment,
    string? ContainmentAction,
    string? RootCause,
    string? CorrectiveActionPlan,
    string? VerificationNotes);

public sealed record TransitionDecision(bool Allowed, string? Reason)
{
    public static TransitionDecision Allow() => new(true, null);
    public static TransitionDecision Deny(string reason) => new(false, reason);
}

public static class CarWorkflow
{
    public static bool CanView(Actor actor, Guid initiatorId, Guid? ownerId, Guid? approverId)
    {
        if (actor.IsInitiator && initiatorId == actor.UserId)
            return true;
        if (actor.IsOwner && ownerId == actor.UserId)
            return true;
        if (actor.IsApprover && (approverId == actor.UserId || ownerId == actor.UserId))
            return true;
        return false;
    }

    public static bool IsFinal(CarStatus status) =>
        status is CarStatus.Closed or CarStatus.Cancelled;

    public static IReadOnlyList<CarStatus> AllowedNext(CarStatus from) => from switch
    {
        CarStatus.Draft => [CarStatus.Open, CarStatus.Cancelled],
        CarStatus.Open => [CarStatus.Containment, CarStatus.Cancelled],
        CarStatus.Containment => [CarStatus.RootCauseAnalysis, CarStatus.Cancelled],
        CarStatus.RootCauseAnalysis => [CarStatus.CorrectiveAction, CarStatus.Cancelled],
        CarStatus.CorrectiveAction => [CarStatus.Verification, CarStatus.Cancelled],
        CarStatus.Verification => [CarStatus.Closed, CarStatus.CorrectiveAction, CarStatus.Cancelled],
        _ => []
    };

    public static bool CanReassignOwner(CarStatus status, bool isApprover) =>
        isApprover && !IsFinal(status);

    public static bool CanComment(CarStatus status) => !IsFinal(status);

    public static bool CanEdit(CarField field, CarStatus status, Actor actor, Guid initiatorId, Guid? ownerId)
    {
        if (IsFinal(status))
            return false;

        var isCreator = actor.UserId == initiatorId && actor.HasInitiatorRights;
        var isAssignedOwner = ownerId is not null && actor.UserId == ownerId && actor.HasOwnerRights;

        return field switch
        {
            CarField.Title or CarField.Description or CarField.Source or CarField.Severity
                or CarField.Plant or CarField.Line or CarField.PartNumber
                or CarField.Owner or CarField.Approver or CarField.DueDate
                => status == CarStatus.Draft && isCreator,
            CarField.ContainmentAction => status == CarStatus.Containment && isAssignedOwner,
            CarField.RootCause => status == CarStatus.RootCauseAnalysis && isAssignedOwner,
            CarField.CorrectiveActionPlan => status == CarStatus.CorrectiveAction && isAssignedOwner,
            CarField.VerificationNotes => status == CarStatus.Verification && actor.IsApprover,
            _ => false
        };
    }

    public static TransitionDecision Evaluate(CorrectiveActionRequest car, Actor actor, TransitionCommand command, DateOnly today, bool selectedApproverHasRole)
    {
        if (IsFinal(car.Status))
            return TransitionDecision.Deny("Closed and Cancelled are final.");

        if (!AllowedNext(car.Status).Contains(command.To))
            return TransitionDecision.Deny("That transition is not allowed.");

        if (command.To == CarStatus.Cancelled)
        {
            if (!actor.IsApprover)
                return TransitionDecision.Deny("Only an approver can cancel a CAR.");
            if (string.IsNullOrWhiteSpace(command.Comment))
                return TransitionDecision.Deny("A comment is required.");
            return TransitionDecision.Allow();
        }

        return (car.Status, command.To) switch
        {
            (CarStatus.Draft, CarStatus.Open) => EvaluateOpen(car, actor, today, selectedApproverHasRole),
            (CarStatus.Open, CarStatus.Containment) => RequireAssignedOwner(car, actor),
            (CarStatus.Containment, CarStatus.RootCauseAnalysis) => RequireAssignedOwner(car, actor, Text(command.ContainmentAction, car.ContainmentAction), "Containment action is required."),
            (CarStatus.RootCauseAnalysis, CarStatus.CorrectiveAction) => RequireAssignedOwner(car, actor, Text(command.RootCause, car.RootCause), "Root cause is required."),
            (CarStatus.CorrectiveAction, CarStatus.Verification) => RequireAssignedOwner(car, actor, Text(command.CorrectiveActionPlan, car.CorrectiveActionPlan), "Corrective action plan is required."),
            (CarStatus.Verification, CarStatus.Closed) => RequireApprover(actor, Text(command.VerificationNotes, car.VerificationNotes), "Verification notes are required."),
            (CarStatus.Verification, CarStatus.CorrectiveAction) => RequireApprover(actor, command.Comment, "A comment is required."),
            _ => TransitionDecision.Deny("That transition is not allowed.")
        };
    }

    private static TransitionDecision EvaluateOpen(CorrectiveActionRequest car, Actor actor, DateOnly today, bool selectedApproverHasRole)
    {
        if (actor.UserId != car.InitiatorId || !actor.HasInitiatorRights)
            return TransitionDecision.Deny("Only the initiator who created this CAR can open it.");
        if (string.IsNullOrWhiteSpace(car.Title))
            return TransitionDecision.Deny("Title is required.");
        if (string.IsNullOrWhiteSpace(car.Description))
            return TransitionDecision.Deny("Description is required.");
        if (string.IsNullOrWhiteSpace(car.Plant))
            return TransitionDecision.Deny("Plant is required.");
        if (car.OwnerId is null)
            return TransitionDecision.Deny("Owner is required.");
        if (car.ApproverId is null || !selectedApproverHasRole)
            return TransitionDecision.Deny("Approver must be a user with the Approver role.");
        if (car.DueDate is null)
            return TransitionDecision.Deny("Due date is required.");
        if (car.DueDate < today)
            return TransitionDecision.Deny("Due date must be today or later.");
        return TransitionDecision.Allow();
    }

    private static TransitionDecision RequireAssignedOwner(CorrectiveActionRequest car, Actor actor, string? requiredText = "ok", string? missingMessage = null)
    {
        if (car.OwnerId is null || actor.UserId != car.OwnerId || !actor.HasOwnerRights)
            return TransitionDecision.Deny("Only the assigned owner can move this CAR.");
        if (string.IsNullOrWhiteSpace(requiredText))
            return TransitionDecision.Deny(missingMessage ?? "A required field is missing.");
        return TransitionDecision.Allow();
    }

    private static TransitionDecision RequireApprover(Actor actor, string? requiredText, string missingMessage)
    {
        if (!actor.IsApprover)
            return TransitionDecision.Deny("Only an approver can do this.");
        if (string.IsNullOrWhiteSpace(requiredText))
            return TransitionDecision.Deny(missingMessage);
        return TransitionDecision.Allow();
    }

    private static string? Text(string? commandValue, string? currentValue) =>
        string.IsNullOrWhiteSpace(commandValue) ? currentValue : commandValue;
}

public enum CarField
{
    Title,
    Description,
    Source,
    Severity,
    Plant,
    Line,
    PartNumber,
    Owner,
    Approver,
    DueDate,
    ContainmentAction,
    RootCause,
    CorrectiveActionPlan,
    VerificationNotes
}
