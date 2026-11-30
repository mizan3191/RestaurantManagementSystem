using Restaurant.Domain.ADM;

namespace Restaurant.DataAccess.Ifaces.ADM;

public interface IADMUserMenu
{
    Task<IList<ADM_UserMenuPermission>> GetByUserAsync(string userId);
    Task SaveAsync(string userId, IEnumerable<ADM_UserMenuPermission> permissions, string userName);
    Task ResetAsync(string userId, string userName);
}
