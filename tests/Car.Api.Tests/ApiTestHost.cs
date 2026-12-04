using System.Security.Claims;
using Car.Application.Cars;
using Car.Domain.Cars;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Car.Api.Tests;

internal static class ApiTestHost
{
    public static void Attach(ControllerBase controller, params string[] roles)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllers();
        services.AddProblemDetails();
        var userId = Guid.NewGuid();
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId.ToString()) };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                RequestServices = services.BuildServiceProvider(),
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))
            }
        };
    }

    public static CarDetail Detail(string status = "Draft") => new(
        Guid.NewGuid(),
        "CAR-2026-0025",
        "Torque check",
        "A sample failed the torque check.",
        "InternalAudit",
        "High",
        "Acme Rockets - Plant 1",
        "Line 1",
        "123-123-24",
        Guid.NewGuid(),
        "Himanshu",
        Guid.NewGuid(),
        "Ram",
        Guid.NewGuid(),
        "Jana",
        new DateOnly(2026, 12, 11),
        null,
        null,
        null,
        null,
        status,
        false,
        DateTimeOffset.Parse("2026-12-04T09:41:00Z"),
        null,
        "row",
        [],
        []);
}

internal sealed class FakeCarService : ICarService
{
    public Actor? Actor { get; private set; }
    public CarListQuery? Query { get; private set; }
    public string? Comment { get; private set; }
    public Exception? Error { get; set; }
    public CarDetail Result { get; set; } = ApiTestHost.Detail();

    public Task<CarDetail> CreateAsync(Actor actor, CreateCarRequest request, string? idempotencyKey, CancellationToken cancellationToken) =>
        Done(actor);

    public Task<CarDetail> UpdateAsync(Actor actor, Guid id, UpdateCarRequest request, CancellationToken cancellationToken) =>
        Done(actor);

    public Task<CarDetail> TransitionAsync(Actor actor, Guid id, TransitionCarRequest request, CancellationToken cancellationToken) =>
        Done(actor);

    public Task<CarDetail> ReassignAsync(Actor actor, Guid id, ReassignOwnerRequest request, CancellationToken cancellationToken) =>
        Done(actor);

    public Task<PagedCars> ListAsync(Actor actor, CarListQuery query, CancellationToken cancellationToken)
    {
        Actor = actor;
        Query = query;
        if (Error is not null) throw Error;
        return Task.FromResult(new PagedCars([], query.Page, query.PageSize, 0));
    }

    public Task<CarDetail> GetAsync(Actor actor, Guid id, CancellationToken cancellationToken) => Done(actor);

    public Task<CarSummary> SummaryAsync(Actor actor, CancellationToken cancellationToken)
    {
        Actor = actor;
        if (Error is not null) throw Error;
        return Task.FromResult(new CarSummary(new Dictionary<string, int>(), new Dictionary<string, int>(), 0));
    }

    public Task<CarDetail> CommentAsync(Actor actor, Guid id, string? comment, CancellationToken cancellationToken)
    {
        Comment = comment;
        return Done(actor);
    }

    private Task<CarDetail> Done(Actor actor)
    {
        Actor = actor;
        if (Error is not null) throw Error;
        return Task.FromResult(Result);
    }
}
