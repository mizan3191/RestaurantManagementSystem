using Microsoft.AspNetCore.Identity;

namespace Restaurant.DataAccess.DbModel;

/// <summary>Identity user extended with JWT refresh-token support.</summary>
public class ApplicationUser : IdentityUser
{
    public string? FullName { get; set; }

    public string? RefreshToken { get; set; }

    public DateTime? RefreshTokenExpiryTime { get; set; }
}
