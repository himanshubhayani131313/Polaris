using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Car.Api.Security;
using Car.Domain.Cars;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace Car.Api.Tests;

public class JwtTokenIssuerTests
{
    private const string Key = "unit-test-signing-key-at-least-32";

    [Fact]
    public void Token_carries_the_person_role_and_lasts_eight_hours()
    {
        var configuration = Config(Key);
        var issuer = new JwtTokenIssuer(configuration);
        var userId = Guid.NewGuid();

        var token = issuer.Create(userId, "ram@example.com", "Ram", [CarRoles.Owner]);

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = true };
        var principal = handler.ValidateToken(token, new TokenValidationParameters
        {
            ValidIssuer = JwtTokenIssuer.Issuer,
            ValidAudience = JwtTokenIssuer.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)),
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        }, out var validated);

        Assert.Equal(userId.ToString(), principal.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.Equal("Ram", principal.Identity!.Name);
        Assert.True(principal.IsInRole(CarRoles.Owner));
        var jwt = Assert.IsType<JwtSecurityToken>(validated);
        Assert.InRange((jwt.ValidTo - jwt.ValidFrom).TotalHours, 7.9, 8.1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("too-short")]
    public void A_short_signing_key_is_rejected(string? key)
    {
        var error = Assert.Throws<InvalidOperationException>(() => JwtTokenIssuer.KeyBytes(Config(key)));
        Assert.Contains("at least 32", error.Message);
    }

    private static IConfiguration Config(string? key) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SigningKey"] = key }).Build();
}
