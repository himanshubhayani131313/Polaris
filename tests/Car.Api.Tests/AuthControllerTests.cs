using Car.Api.Controllers;
using Car.Api.Security;
using Car.Domain.Cars;
using Car.Domain.Identity;
using Car.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Car.Api.Tests;

public class AuthControllerTests
{
    [Fact]
    public async Task Login_returns_a_token_for_the_right_password()
    {
        await using var db = NewDb();
        var user = await Seed(db, "himanshu@example.com", "Himanshu", CarRoles.Initiator);
        var controller = Controller(db);

        var result = await controller.Login(new LoginRequest("  himanshu@example.com  ", "right-password"), CancellationToken.None);

        var body = Assert.IsType<LoginResponse>(result.Value);
        Assert.Equal(user.Id, body.Id);
        Assert.Equal("Himanshu", body.DisplayName);
        Assert.Contains(CarRoles.Initiator, body.Roles);
        Assert.False(string.IsNullOrWhiteSpace(body.AccessToken));
    }

    [Fact]
    public async Task Login_rejects_a_wrong_password()
    {
        await using var db = NewDb();
        await Seed(db, "ram@example.com", "Ram", CarRoles.Owner);
        var controller = Controller(db);

        var result = await controller.Login(new LoginRequest("ram@example.com", "wrong"), CancellationToken.None);

        var problem = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status401Unauthorized, problem.StatusCode);
    }

    [Fact]
    public async Task Login_locks_after_five_failures()
    {
        await using var db = NewDb();
        await Seed(db, "jana@example.com", "Jana", CarRoles.Approver);
        var controller = Controller(db);

        for (var attempt = 0; attempt < 5; attempt++)
            await controller.Login(new LoginRequest("jana@example.com", "wrong"), CancellationToken.None);

        var result = await controller.Login(new LoginRequest("jana@example.com", "right-password"), CancellationToken.None);

        var problem = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status429TooManyRequests, problem.StatusCode);
    }

    [Fact]
    public void Logout_clears_nothing_on_the_server()
    {
        var controller = Controller(NewDb());

        var result = controller.Logout();

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public void Me_reads_the_token_claims()
    {
        var controller = Controller(NewDb());
        ApiTestHost.Attach(controller, CarRoles.Initiator);

        var result = controller.Me();

        Assert.Equal("Car.Initiator", Assert.Single(result.Value!.Roles));
    }

    private static AuthController Controller(CarDbContext db)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SigningKey"] = "unit-test-signing-key-at-least-32" })
            .Build();
        var controller = new AuthController(db, new LoginThrottle(), new JwtTokenIssuer(configuration), TimeProvider.System);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllers();
        services.AddProblemDetails();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() }
        };
        return controller;
    }

    private static CarDbContext NewDb()
    {
        var options = new DbContextOptionsBuilder<CarDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        return new CarDbContext(options);
    }

    private static async Task<AppUser> Seed(CarDbContext db, string email, string name, string role)
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = email,
            DisplayName = name,
            Roles = [new UserRoleGrant { Role = role }]
        };
        user.PasswordHash = new PasswordHasher<AppUser>().HashPassword(user, "right-password");
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }
}
