using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FinanceTracker.Models;
using Microsoft.IdentityModel.Tokens;

namespace FinanceTracker.Services;

public class JwtService
{
    private readonly IConfiguration _config;

    public JwtService(IConfiguration config)
    {
        _config = config;
    }

    public static string ResolveSigningKey(IConfiguration config)
    {
        var key = config["Jwt:Key"];
        if (!string.IsNullOrWhiteSpace(key))
        {
            return key;
        }

        var envKey = Environment.GetEnvironmentVariable("JWT_SECRET");
        if (!string.IsNullOrWhiteSpace(envKey))
        {
            return envKey;
        }

        // Fallback key for initial demo testing; override via JWT_SECRET in production
        return "FinanceTracker_Demo_Signing_Key_Change_Me_In_Prod_2026!";
    }

    public (string Token, DateTime ExpiresAt) CreateToken(AppUser user)
    {
        var key = ResolveSigningKey(_config);
        var issuer = _config["Jwt:Issuer"] ?? "FinanceTracker";
        var audience = _config["Jwt:Audience"] ?? "FinanceTrackerUsers";
        var expiryHours = int.TryParse(_config["Jwt:ExpiryHours"], out var h) ? h : 24;

        var expiresAt = DateTime.UtcNow.AddHours(expiryHours);
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Role, user.Role)
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials
        );

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}
