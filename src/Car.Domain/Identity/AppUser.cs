namespace Car.Domain.Identity;

public sealed class AppUser
{
    public Guid Id { get; set; }
    public string Email { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public List<UserRoleGrant> Roles { get; set; } = [];
}

public sealed class UserRoleGrant
{
    public Guid UserId { get; set; }
    public string Role { get; set; } = "";
    public AppUser User { get; set; } = null!;
}
