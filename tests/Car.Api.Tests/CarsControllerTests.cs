using Car.Api.Controllers;
using Car.Application.Cars;
using Car.Domain.Cars;

namespace Car.Api.Tests;

public class CarsControllerTests
{
    [Fact]
    public async Task List_passes_search_and_the_signed_in_role()
    {
        var cars = new FakeCarService();
        var controller = new CarsController(cars);
        ApiTestHost.Attach(controller, CarRoles.Initiator);

        var result = await controller.List(null, null, null, null, null, "CAR-2026-0001", "createdAt", 2, 20);

        var page = Assert.IsType<PagedCars>(result.Value);
        Assert.Equal(2, page.Page);
        Assert.Equal("CAR-2026-0001", cars.Query!.Search);
        Assert.True(cars.Actor!.IsInitiator);
        Assert.False(cars.Actor.IsOwner);
        Assert.False(cars.Actor.IsApprover);
    }

    [Fact]
    public async Task Get_returns_the_car()
    {
        var cars = new FakeCarService();
        var controller = new CarsController(cars);
        ApiTestHost.Attach(controller, CarRoles.Owner);

        var result = await controller.Get(cars.Result.Id, CancellationToken.None);

        Assert.Equal("CAR-2026-0025", result.Value!.Number);
        Assert.True(cars.Actor!.IsOwner);
    }

    [Fact]
    public async Task Comment_turns_a_closed_car_into_a_400()
    {
        var cars = new FakeCarService { Error = new CarRequestException(400, "Comments are closed once a CAR is Closed or Cancelled.") };
        var controller = new CarsController(cars);
        ApiTestHost.Attach(controller, CarRoles.Approver);

        var result = await controller.Comment(Guid.NewGuid(), new AddCommentRequest("Too late."), CancellationToken.None);

        var problem = Assert.IsAssignableFrom<Microsoft.AspNetCore.Mvc.ObjectResult>(result.Result);
        Assert.Equal(400, problem.StatusCode);
    }

    [Fact]
    public async Task Missing_car_is_a_404()
    {
        var cars = new FakeCarService { Error = new CarRequestException(404, "CAR not found.") };
        var controller = new CarsController(cars);
        ApiTestHost.Attach(controller, CarRoles.Initiator);

        var result = await controller.Get(Guid.NewGuid(), CancellationToken.None);

        var problem = Assert.IsAssignableFrom<Microsoft.AspNetCore.Mvc.ObjectResult>(result.Result);
        Assert.Equal(404, problem.StatusCode);
    }

    [Fact]
    public async Task Create_returns_201_with_the_new_car()
    {
        var cars = new FakeCarService();
        var controller = new CarsController(cars);
        ApiTestHost.Attach(controller, CarRoles.Initiator, CarRoles.Owner, CarRoles.Approver);

        var result = await controller.Create(new CreateCarRequest("Torque check", "Failed.", "InternalAudit", "High", "Plant 1", null, null, null, null, null), CancellationToken.None);

        var created = Assert.IsType<Microsoft.AspNetCore.Mvc.CreatedAtActionResult>(result.Result);
        Assert.Equal(201, created.StatusCode);
        Assert.True(cars.Actor!.IsInitiator);
        Assert.True(cars.Actor.IsOwner);
        Assert.True(cars.Actor.IsApprover);
    }
}
