using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using Restaurant.Common;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Managers.ADM;
using Restaurant.Domain.ADM;

namespace Restaurant.Web.Services;

public interface IMenuAccessService
{
    Task<IReadOnlyList<MenuDefinition>> GetVisibleMenusAsync();
    Task<bool> IsAllowedAsync(string menuKey);
    Task<Dictionary<string, bool>> GetEffectiveAsync(string userId, IReadOnlyList<string> roles);
    Task SaveAsync(string userId, IReadOnlyDictionary<string, bool> permissions, string recordedBy);
    Task ResetAsync(string userId, string recordedBy);
}

public class MenuAccessService(
    AuthenticationStateProvider authenticationState,
    IDbContextFactory<RestaurantDbConModel> contextFactory) : IMenuAccessService
{
    private readonly AuthenticationStateProvider m_Auth = authenticationState;
    private readonly IDbContextFactory<RestaurantDbConModel> m_ContextFactory = contextFactory;

    public async Task<IReadOnlyList<MenuDefinition>> GetVisibleMenusAsync()
    {
        var current = await GetCurrentAsync();
        if (!current.IsAuthenticated)
            return AppMenus.All.Where(m => m.Key is AppMenus.Register or AppMenus.CustomerMenu).ToArray();

        var effective = await GetEffectiveAsync(current.UserId, current.Roles);
        return AppMenus.All.Where(m => effective.TryGetValue(m.Key, out var allowed) && allowed).ToArray();
    }

    public async Task<bool> IsAllowedAsync(string menuKey)
    {
        var current = await GetCurrentAsync();

        // Anonymous visitors can browse the public menu and register; ordering still requires login.
        if (!current.IsAuthenticated)
            return menuKey is AppMenus.Register or AppMenus.CustomerMenu;

        var effective = await GetEffectiveAsync(current.UserId, current.Roles);
        return effective.TryGetValue(menuKey, out var allowed) && allowed;
    }

    public async Task<Dictionary<string, bool>> GetEffectiveAsync(string userId, IReadOnlyList<string> roles)
    {
        var rows = await new ADMUserMenuManager(m_ContextFactory).GetByUserAsync(userId);

        var overrides = rows.ToDictionary(r => r.MenuKey, r => r.IsAllowed, StringComparer.OrdinalIgnoreCase);

        var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var menu in AppMenus.All)
        {
            if (overrides.TryGetValue(menu.Key, out var explicitValue))
            {
                result[menu.Key] = explicitValue;
                continue;
            }

            result[menu.Key] = menu.DefaultRoles.Any(role =>
                roles.Contains(role, StringComparer.OrdinalIgnoreCase));
        }

        if (roles.Contains(AppConstants.Admin, StringComparer.OrdinalIgnoreCase)
            || roles.Contains(AppConstants.Manager, StringComparer.OrdinalIgnoreCase))
        {
            result[AppMenus.UserMenuAccess] = true;
        }

        return result;
    }

    public async Task SaveAsync(string userId, IReadOnlyDictionary<string, bool> permissions, string recordedBy)
    {
        var rows = permissions.Select(pair => new ADM_UserMenuPermission
        {
            MenuKey = pair.Key,
            IsAllowed = pair.Value
        }).ToList();

        await new ADMUserMenuManager(m_ContextFactory).SaveAsync(userId, rows, recordedBy);
    }

    public async Task ResetAsync(string userId, string recordedBy)
    {
        await new ADMUserMenuManager(m_ContextFactory).ResetAsync(userId, recordedBy);
    }

    private async Task<CurrentUser> GetCurrentAsync()
    {
        var state = await m_Auth.GetAuthenticationStateAsync();
        var principal = state.User;
        var isAuthenticated = principal?.Identity?.IsAuthenticated == true;

        var userId = principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
        var roles = principal?.Claims
                        .Where(c => c.Type == ClaimTypes.Role || c.Type == "role")
                        .Select(c => c.Value)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList()
                    ?? new List<string>();

        return new CurrentUser(userId, roles, isAuthenticated);
    }

    private sealed record CurrentUser(string UserId, IReadOnlyList<string> Roles, bool IsAuthenticated);
}
