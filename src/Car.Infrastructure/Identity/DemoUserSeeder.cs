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
        ("himanshu@acme.test", "Himanshu", CarRoles.Initiator),
        ("ram@acme.test", "Ram", CarRoles.Owner),
        ("jana@acme.test", "Jana", CarRoles.Approver),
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

        var hasher = new PasswordHasher<AppUser>();
        var existing = await db.Users.Include(user => user.Roles).ToListAsync(cancellationToken);
        var added = 0;
        foreach (var (email, name, role) in DemoUsers.All)
        {
            var user = existing.FirstOrDefault(item => string.Equals(item.Email, email, StringComparison.OrdinalIgnoreCase));
            if (user is null)
            {
                user = new AppUser
                {
                    Id = Guid.NewGuid(),
                    Email = email,
                    DisplayName = name
                };
                user.PasswordHash = hasher.HashPassword(user, password);
                if (role is not null)
                    user.Roles.Add(new UserRoleGrant { UserId = user.Id, Role = role });
                db.Users.Add(user);
                added++;
                continue;
            }

            if (role is not null && user.Roles.All(grant => !string.Equals(grant.Role, role, StringComparison.Ordinal)))
                user.Roles.Add(new UserRoleGrant { UserId = user.Id, Role = role });
        }

        if (db.ChangeTracker.HasChanges())
            await db.SaveChangesAsync(cancellationToken);
        if (added > 0)
            logger.LogInformation("Seeded {Count} demo users. Existing users and roles were left in place.", added);
    }
}
