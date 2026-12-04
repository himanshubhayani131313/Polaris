using Car.Domain.Cars;
using Car.Domain.Identity;
using Car.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Car.Infrastructure.Identity;

public static class DemoUsers
{
    public static readonly (string Email, string Name, string? Role)[] All =
    [
        ("initiator-a@acme.test", "Initiator A", CarRoles.Initiator),
        ("initiator-b@acme.test", "Initiator B", CarRoles.Initiator),
        ("owner-a@acme.test", "Owner A", CarRoles.Owner),
        ("owner-b@acme.test", "Owner B", CarRoles.Owner),
        ("owner-c@acme.test", "Owner C", CarRoles.Owner),
        ("approver-a@acme.test", "Approver A", CarRoles.Approver),
        ("approver-b@acme.test", "Approver B", CarRoles.Approver),
        ("norole@acme.test", "No Role", null)
    ];
}

public static class DemoUserSeeder
{
    public static async Task SeedAsync(CarDbContext db, string? password, ILogger logger, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:DemoPassword is not set. Demo users were not created.");
            return;
        }

        if (await db.Users.AnyAsync(cancellationToken))
            return;

        var hasher = new PasswordHasher<AppUser>();
        foreach (var (email, name, role) in DemoUsers.All)
        {
            var user = new AppUser
            {
                Id = Guid.NewGuid(),
                Email = email,
                DisplayName = name
            };
            user.PasswordHash = hasher.HashPassword(user, password);
            if (role is not null)
                user.Roles.Add(new UserRoleGrant { UserId = user.Id, Role = role });
            db.Users.Add(user);
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Count} demo users.", DemoUsers.All.Length);
    }
}
