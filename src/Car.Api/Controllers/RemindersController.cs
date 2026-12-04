using Car.Api.Notifications;
using Car.Domain.Cars;
using Microsoft.AspNetCore.Mvc;

namespace Car.Api.Controllers;

[ApiController]
[Route("api/v1/admin/reminders")]
public sealed class RemindersController(ReminderRunner reminders) : ControllerBase
{
    [HttpPost("run")]
    public async Task<ActionResult<ReminderRunResponse>> Run(CancellationToken cancellationToken)
    {
        if (!User.IsInRole(CarRoles.Approver))
            return Problem(title: "Only an approver can run reminders.", statusCode: StatusCodes.Status403Forbidden);
        var queued = await reminders.RunAsync(cancellationToken);
        return new ReminderRunResponse(queued);
    }
}

public sealed record ReminderRunResponse(int Queued);
