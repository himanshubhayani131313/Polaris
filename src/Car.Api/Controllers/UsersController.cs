using Car.Infrastructure.Identity;
using Car.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Car.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
public sealed class UsersController(CarDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserListItem>>> List(CancellationToken cancellationToken)
    {
        var roster = DemoUsers.All.Select(user => user.Email).ToArray();
        var users = await db.Users
            .AsNoTracking()
            .Include(x => x.Roles)
            .Where(x => roster.Contains(x.Email))
            .OrderBy(x => x.DisplayName)
            .Select(x => new UserListItem(x.Id, x.DisplayName, x.Email, x.Roles.Select(role => role.Role).ToArray()))
            .ToListAsync(cancellationToken);
        return users;
    }
}

public sealed record UserListItem(Guid Id, string DisplayName, string Email, IReadOnlyList<string> Roles);
