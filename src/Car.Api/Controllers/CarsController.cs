using System.Security.Claims;
using Car.Application.Cars;
using Car.Domain.Cars;
using Microsoft.AspNetCore.Mvc;

namespace Car.Api.Controllers;

[ApiController]
[Route("api/v1/cars")]
public sealed class CarsController(ICarService cars) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedCars>> List(
        [FromQuery] string? status,
        [FromQuery] string? severity,
        [FromQuery] string? plant,
        [FromQuery] Guid? ownerId,
        [FromQuery] bool? overdue,
        [FromQuery] string? search,
        [FromQuery] string? sort,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await cars.ListAsync(CurrentActor(), new CarListQuery(status, severity, plant, ownerId, overdue, search, sort, page, pageSize), cancellationToken);
        }
        catch (CarRequestException ex)
        {
            return Fail(ex);
        }
    }

    [HttpGet("summary")]
    public async Task<ActionResult<CarSummary>> Summary(CancellationToken cancellationToken) =>
        await cars.SummaryAsync(CurrentActor(), cancellationToken);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CarDetail>> Get(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return await cars.GetAsync(CurrentActor(), id, cancellationToken);
        }
        catch (CarRequestException ex)
        {
            return Fail(ex);
        }
    }

    [HttpPost]
    public async Task<ActionResult<CarDetail>> Create([FromBody] CreateCarRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var created = await cars.CreateAsync(CurrentActor(), request, Request.Headers["Idempotency-Key"].FirstOrDefault(), cancellationToken);
            return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
        }
        catch (CarRequestException ex)
        {
            return Fail(ex);
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CarDetail>> Update(Guid id, [FromBody] UpdateCarRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await cars.UpdateAsync(CurrentActor(), id, request, cancellationToken);
        }
        catch (CarRequestException ex)
        {
            return Fail(ex);
        }
    }

    [HttpPost("{id:guid}/transitions")]
    public async Task<ActionResult<CarDetail>> Transition(Guid id, [FromBody] TransitionCarRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await cars.TransitionAsync(CurrentActor(), id, request, cancellationToken);
        }
        catch (CarRequestException ex)
        {
            return Fail(ex);
        }
    }

    [HttpPost("{id:guid}/comments")]
    public async Task<ActionResult<CarDetail>> Comment(Guid id, [FromBody] AddCommentRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await cars.CommentAsync(CurrentActor(), id, request.Comment, cancellationToken);
        }
        catch (CarRequestException ex)
        {
            return Fail(ex);
        }
    }

    [HttpPost("{id:guid}/owner")]
    public async Task<ActionResult<CarDetail>> Reassign(Guid id, [FromBody] ReassignOwnerRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await cars.ReassignAsync(CurrentActor(), id, request, cancellationToken);
        }
        catch (CarRequestException ex)
        {
            return Fail(ex);
        }
    }

    private Actor CurrentActor()
    {
        var id = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return new Actor(
            id,
            User.IsInRole(CarRoles.Initiator),
            User.IsInRole(CarRoles.Owner),
            User.IsInRole(CarRoles.Approver));
    }

    private ObjectResult Fail(CarRequestException ex) =>
        Problem(title: ex.Title, detail: ex.Message, statusCode: ex.StatusCode);
}
