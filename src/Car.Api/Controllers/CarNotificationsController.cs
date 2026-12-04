using System.Security.Claims;
using Car.Domain.Cars;
using Car.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Car.Api.Controllers;

[ApiController]
[Route("api/v1/cars/{carId:guid}/notifications")]
public sealed class CarNotificationsController(CarDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CarNotificationResponse>>> List(Guid carId, CancellationToken cancellationToken)
    {
        var car = await db.Cars.AsNoTracking().SingleOrDefaultAsync(item => item.Id == carId, cancellationToken);
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var actor = new Actor(
            userId,
            User.IsInRole(CarRoles.Initiator),
            User.IsInRole(CarRoles.Owner),
            User.IsInRole(CarRoles.Approver));
        if (car is null || !CarWorkflow.CanView(actor, car.InitiatorId, car.OwnerId, car.ApproverId))
            return Problem(title: "CAR not found.", detail: "CAR not found.", statusCode: StatusCodes.Status404NotFound);

        var rows = await db.NotificationOutbox.AsNoTracking()
            .Where(item => item.CarId == carId)
            .OrderByDescending(item => item.CreatedAt)
            .Select(item => new CarNotificationResponse(item.Id, item.EventType, item.Channel, item.Recipient, item.CreatedAt, item.SentAt, item.Attempts))
            .ToListAsync(cancellationToken);
        return rows;
    }
}

public sealed record CarNotificationResponse(
    Guid Id,
    string EventType,
    string Channel,
    string Recipient,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt,
    int Attempts);
