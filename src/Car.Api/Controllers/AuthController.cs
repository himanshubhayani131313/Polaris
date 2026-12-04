using System.Security.Claims;
using Car.Api.Security;
using Car.Domain.Identity;
using Car.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Car.Api.Controllers;

[ApiController]
[Route("auth")]
public sealed class AuthController(CarDbContext db, LoginThrottle throttle, JwtTokenIssuer tokens, TimeProvider clock) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var email = (request.Email ?? "").Trim();
        if (throttle.IsLocked(email, clock.GetUtcNow(), out var remaining))
            return Problem(title: "Too many sign-in attempts.", detail: $"Try again in {Math.Ceiling(remaining.TotalSeconds)} seconds.", statusCode: StatusCodes.Status429TooManyRequests);

        var user = await db.Users.Include(x => x.Roles).SingleOrDefaultAsync(x => x.Email == email, cancellationToken);
        var hasher = new PasswordHasher<AppUser>();
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password ?? "") == PasswordVerificationResult.Failed)
        {
            throttle.RegisterFailure(email, clock.GetUtcNow());
            return Problem(title: "Sign-in failed.", detail: "Email or password is incorrect.", statusCode: StatusCodes.Status401Unauthorized);
        }

        throttle.Reset(email);
        var roles = user.Roles.Select(x => x.Role).ToArray();
        var token = tokens.Create(user.Id, user.Email, user.DisplayName, roles);
        return new LoginResponse(user.Id, user.DisplayName, user.Email, roles, token);
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public IActionResult Logout() => NoContent();

    [Authorize]
    [HttpGet("me")]
    public ActionResult<CurrentUserResponse> Me()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(id, out var userId))
            return Unauthorized();
        return CurrentUser(
            userId,
            User.Identity?.Name ?? "",
            User.FindFirstValue(ClaimTypes.Email) ?? "",
            User.FindAll(ClaimTypes.Role).Select(x => x.Value).ToArray());
    }

    private static CurrentUserResponse CurrentUser(Guid id, string name, string email, IReadOnlyList<string> roles) =>
        new(id, name, email, roles);
}

public sealed record LoginRequest(string? Email, string? Password);
public sealed record CurrentUserResponse(Guid Id, string DisplayName, string Email, IReadOnlyList<string> Roles);
public sealed record LoginResponse(Guid Id, string DisplayName, string Email, IReadOnlyList<string> Roles, string AccessToken);
