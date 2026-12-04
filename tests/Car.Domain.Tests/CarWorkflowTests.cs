using Car.Domain.Cars;

namespace Car.Domain.Tests;

public class CarWorkflowTests
{
    private static readonly Guid InitiatorId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid ApproverId = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 4);

    [Theory]
    [InlineData(CarStatus.Draft, CarStatus.Open)]
    [InlineData(CarStatus.Open, CarStatus.Containment)]
    [InlineData(CarStatus.Containment, CarStatus.RootCauseAnalysis)]
    [InlineData(CarStatus.RootCauseAnalysis, CarStatus.CorrectiveAction)]
    [InlineData(CarStatus.CorrectiveAction, CarStatus.Verification)]
    [InlineData(CarStatus.Verification, CarStatus.Closed)]
    public void Happy_path_steps_are_allowed_for_the_right_person(CarStatus from, CarStatus to)
    {
        var car = Sample(from);
        var actor = from == CarStatus.Draft ? Initiator() : from == CarStatus.Verification ? Approver() : Owner();
        var command = Command(to);

        var decision = CarWorkflow.Evaluate(car, actor, command, Today, selectedApproverHasRole: true);

        Assert.True(decision.Allowed, decision.Reason);
    }

    [Fact]
    public void Owner_sees_only_cars_assigned_to_them()
    {
        Assert.True(CarWorkflow.CanView(Owner(), Guid.NewGuid(), OwnerId, ApproverId));
        Assert.False(CarWorkflow.CanView(Owner(), Guid.NewGuid(), Guid.NewGuid(), ApproverId));
    }

    [Fact]
    public void Approver_sees_only_cars_assigned_to_them()
    {
        Assert.True(CarWorkflow.CanView(Approver(), Guid.NewGuid(), OwnerId, ApproverId));
        Assert.True(CarWorkflow.CanView(Approver(), Guid.NewGuid(), ApproverId, Guid.NewGuid()));
        Assert.False(CarWorkflow.CanView(Approver(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void Initiator_sees_only_cars_they_created()
    {
        Assert.True(CarWorkflow.CanView(Initiator(), InitiatorId, Guid.NewGuid(), Guid.NewGuid()));
        Assert.False(CarWorkflow.CanView(Initiator(), Guid.NewGuid(), OwnerId, ApproverId));
    }

    [Fact]
    public void Owner_cannot_close()
    {
        var decision = CarWorkflow.Evaluate(Sample(CarStatus.Verification), Owner(), Command(CarStatus.Closed), Today, true);
        Assert.False(decision.Allowed);
    }

    [Fact]
    public void Initiator_cannot_move_an_open_car()
    {
        var decision = CarWorkflow.Evaluate(Sample(CarStatus.Open), Initiator(), Command(CarStatus.Containment), Today, true);
        Assert.False(decision.Allowed);
    }

    [Fact]
    public void Past_due_date_cannot_open()
    {
        var car = Sample(CarStatus.Draft);
        car.DueDate = Today.AddDays(-1);
        var decision = CarWorkflow.Evaluate(car, Initiator(), Command(CarStatus.Open), Today, true);
        Assert.False(decision.Allowed);
        Assert.Equal("Due date must be today or later.", decision.Reason);
    }

    [Fact]
    public void Cancel_requires_an_approver_and_a_comment()
    {
        var noComment = CarWorkflow.Evaluate(Sample(CarStatus.Open), Approver(), new TransitionCommand(CarStatus.Cancelled, " ", null, null, null, null), Today, true);
        Assert.False(noComment.Allowed);

        var byOwner = CarWorkflow.Evaluate(Sample(CarStatus.Open), Owner(), new TransitionCommand(CarStatus.Cancelled, "Duplicate.", null, null, null, null), Today, true);
        Assert.False(byOwner.Allowed);

        var allowed = CarWorkflow.Evaluate(Sample(CarStatus.Open), Approver(), new TransitionCommand(CarStatus.Cancelled, "Duplicate.", null, null, null, null), Today, true);
        Assert.True(allowed.Allowed);
    }

    [Fact]
    public void An_illegal_jump_is_refused()
    {
        var decision = CarWorkflow.Evaluate(Sample(CarStatus.Draft), Initiator(), Command(CarStatus.Closed), Today, true);
        Assert.False(decision.Allowed);
    }

    [Fact]
    public void Reject_requires_an_approver_and_a_comment()
    {
        var noComment = CarWorkflow.Evaluate(Sample(CarStatus.Verification), Approver(), new TransitionCommand(CarStatus.CorrectiveAction, " ", null, null, null, null), Today, true);
        Assert.False(noComment.Allowed);

        var byOwner = CarWorkflow.Evaluate(Sample(CarStatus.Verification), Owner(), Command(CarStatus.CorrectiveAction), Today, true);
        Assert.False(byOwner.Allowed);
    }

    [Fact]
    public void Open_requires_a_title()
    {
        var car = Sample(CarStatus.Draft);
        car.Title = " ";
        var decision = CarWorkflow.Evaluate(car, Initiator(), Command(CarStatus.Open), Today, true);
        Assert.False(decision.Allowed);
        Assert.Equal("Title is required.", decision.Reason);
    }

    [Fact]
    public void Closed_car_cannot_move()
    {
        var decision = CarWorkflow.Evaluate(Sample(CarStatus.Closed), Approver(), Command(CarStatus.Cancelled), Today, true);
        Assert.False(decision.Allowed);
    }

    private static CorrectiveActionRequest Sample(CarStatus status) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Torque check out of range",
        Description = "A sample assembly failed the torque check.",
        Source = CarSource.InternalAudit,
        Severity = CarSeverity.High,
        Plant = "Acme Rockets - Plant 1",
        InitiatorId = InitiatorId,
        OwnerId = OwnerId,
        ApproverId = ApproverId,
        DueDate = Today,
        Status = status,
        ContainmentAction = "Quarantined the affected assemblies.",
        RootCause = "The torque tool calibration had drifted.",
        CorrectiveActionPlan = "Recalibrate the tool and add a weekly check.",
        VerificationNotes = "Three follow-up checks met the target."
    };

    private static TransitionCommand Command(CarStatus to) => new(
        to,
        to == CarStatus.CorrectiveAction ? "The fix did not hold." : null,
        "Quarantined the affected assemblies.",
        "The torque tool calibration had drifted.",
        "Recalibrate the tool and add a weekly check.",
        "Three follow-up checks met the target.");

    private static Actor Initiator() => new(InitiatorId, true, false, false);
    private static Actor Owner() => new(OwnerId, false, true, false);
    private static Actor Approver() => new(ApproverId, false, false, true);
}
