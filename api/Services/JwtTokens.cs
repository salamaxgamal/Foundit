using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Foundit.Api.Data;
using Microsoft.IdentityModel.Tokens;

namespace Foundit.Api.Services;

public sealed class JwtTokens(IConfiguration configuration)
{
    public string Create(User user)
    {
        var issuer = configuration["Jwt:Issuer"] ?? "Foundit";
        var audience = configuration["Jwt:Audience"] ?? "Foundit.Web";
        var secret = configuration["Jwt:Key"] ?? throw new InvalidOperationException("JWT key is missing.");
        var expiresHours = int.TryParse(configuration["Jwt:ExpiresHours"], out var hours) ? hours : 24;
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email)
        };
        var admins = configuration.GetSection("AdminEmails").Get<string[]>() ?? [];
        if (admins.Any(email => string.Equals(email.Trim(), user.Email, StringComparison.OrdinalIgnoreCase)))
            claims.Add(new Claim("admin", "true"));

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(issuer, audience, claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddHours(expiresHours),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
