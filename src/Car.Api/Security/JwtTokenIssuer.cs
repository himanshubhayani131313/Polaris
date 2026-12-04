using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Car.Api.Security;

public sealed class JwtTokenIssuer(IConfiguration configuration)
{
    public const string Issuer = "car-api";
    public const string Audience = "car-web";

    public string Create(Guid userId, string email, string displayName, IEnumerable<string> roles)
    {
        var credentials = new SigningCredentials(new SymmetricSecurityKey(KeyBytes()), SecurityAlgorithms.HmacSha256);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.Email, email),
            new(ClaimTypes.Name, displayName)
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: now,
            expires: now.AddHours(8),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static byte[] KeyBytes(IConfiguration configuration)
    {
        var key = configuration["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32)
            throw new InvalidOperationException("Jwt:SigningKey must be set in appsettings.json and be at least 32 characters.");
        return Encoding.UTF8.GetBytes(key);
    }

    private byte[] KeyBytes() => KeyBytes(configuration);
}
