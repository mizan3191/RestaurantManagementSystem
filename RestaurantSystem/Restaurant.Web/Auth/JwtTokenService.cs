using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Restaurant.DataAccess.DbModel;

namespace Restaurant.Web.Auth;

/// <summary>JWT + refresh-token support for future API/mobile clients.</summary>
public sealed class JwtTokenService
{
    private readonly IConfiguration m_Config;
    private readonly UserManager<ApplicationUser> m_UserManager;

    public JwtTokenService(IConfiguration config, UserManager<ApplicationUser> userManager)
    {
        m_Config = config;
        m_UserManager = userManager;
    }

    public async Task<(string Token, string RefreshToken)> IssueAsync(ApplicationUser user)
    {
        var roles = await m_UserManager.GetRolesAsync(user);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(
            m_Config["Jwt:Key"] ?? "REPLACE_WITH_A_LONG_RANDOM_SECRET_KEY_12345"));
        var token = new JwtSecurityToken(
            issuer: m_Config["Jwt:Issuer"],
            audience: m_Config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        var refresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        user.RefreshToken = refresh;
        user.RefreshTokenExpiryTime = DateTime.UtcNow.AddDays(7);
        await m_UserManager.UpdateAsync(user);

        return (new JwtSecurityTokenHandler().WriteToken(token), refresh);
    }
}
