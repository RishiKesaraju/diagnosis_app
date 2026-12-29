using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using WoundAI.Api.Data;

namespace WoundAI.Api.Services;

public sealed class TokenService
{
    public const string Issuer = "woundai", Audience = "woundai-app", UidClaim = "uid";
    public SymmetricSecurityKey SigningKey { get; }

    public TokenService(string key)
    {
        if (key.Length < 32) throw new ArgumentException("Jwt:Key must be at least 32 characters.");
        SigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
    }

    public string Create(User u)
    {
        var claims = new[] { new Claim(UidClaim, u.Id.ToString()), new Claim("email", u.Email) };
        var token = new JwtSecurityToken(Issuer, Audience, claims, expires: DateTime.UtcNow.AddDays(14),
            signingCredentials: new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public static class PrincipalExtensions
{
    public static Guid Uid(this ClaimsPrincipal p) =>
        Guid.TryParse(p.FindFirstValue(TokenService.UidClaim), out var id) ? id : Guid.Empty;
}
