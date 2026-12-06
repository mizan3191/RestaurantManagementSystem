using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Restaurant.Common;
using Restaurant.DataAccess.DbModel;
using Restaurant.Web.Pages;
using Restaurant.Web.Services;

namespace Restaurant.Web.Pages.ADM;

public partial class ADMUserMenuAccess(
    IConfiguration configuration,
    IMenuAccessService menuAccess) : SecurityPage
{
    private readonly IConfiguration m_Config = configuration;
    private readonly IMenuAccessService m_MenuAccess = menuAccess;

    public IReadOnlyList<UserOption> Users { get; private set; } = Array.Empty<UserOption>();
    public string SelectedUserId { get; set; } = string.Empty;
    public IReadOnlyList<string> SelectedUserRoles { get; private set; } = Array.Empty<string>();

    public Dictionary<string, bool> Permissions { get; private set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public string ErrorMessage { get; set; } = string.Empty;
    public string SuccessMessage { get; set; } = string.Empty;
    public bool IsBusy { get; set; }

    public string SearchText { get; set; } = string.Empty;

    public int TotalMenus => AppMenus.All.Count;
    public int GrantedCount => AppMenus.All.Count(m => IsAllowed(m.Key));
    public int ProgressPercent => TotalMenus == 0
        ? 0
        : (int)Math.Round(GrantedCount * 100.0 / TotalMenus);

    public IReadOnlyList<MenuGroupView> VisibleGroups
    {
        get
        {
            var term = SearchText.Trim();

            return AppMenus.All
                .Where(m => string.IsNullOrWhiteSpace(term)
                            || m.Label.Contains(term, StringComparison.OrdinalIgnoreCase)
                            || m.Path.Contains(term, StringComparison.OrdinalIgnoreCase)
                            || m.Key.Contains(term, StringComparison.OrdinalIgnoreCase)
                            || GroupLabel(m.Group).Contains(term, StringComparison.OrdinalIgnoreCase))
                .GroupBy(m => m.Group)
                .Select(g => new MenuGroupView(g.Key, g.ToList()))
                .ToList();
        }
    }

    public int GroupTotal(string group) =>
        AppMenus.All.Count(m => m.Group == group);

    public int GroupGranted(string group) =>
        AppMenus.All.Count(m => m.Group == group && IsAllowed(m.Key));

    public void ToggleGroup(string group, bool granted)
    {
        foreach (var menu in AppMenus.All.Where(m => m.Group == group))
            Permissions[menu.Key] = granted;

        SuccessMessage = string.Empty;
    }

    public void SelectAllVisible()
    {
        foreach (var group in VisibleGroups)
        {
            foreach (var menu in group.Menus)
                Permissions[menu.Key] = true;
        }

        SuccessMessage = string.Empty;
    }

    public static string GroupLabel(string group) => group switch
    {
        "MENU" => "Menu & Catalog",
        "ORDERS" => "Orders & Kitchen",
        "ONLINE" => "Online Store",
        "SECURITY" => "Security",
        "FINANCE" => "Finance & Reports",
        "ADMIN" => "Administration",
        _ => group
    };

    public static string GroupIcon(string group) => group switch
    {
        "MENU" => "🍔",
        "ORDERS" => "🧾",
        "ONLINE" => "🛍️",
        "SECURITY" => "🔐",
        "FINANCE" => "💰",
        "ADMIN" => "🛡️",
        _ => "📁"
    };

    public static string RoleClass(string role)
    {
        var text = role.ToLowerInvariant();
        if (text.Contains("admin")) return "admin";
        if (text.Contains("manager")) return "manager";
        if (text.Contains("cashier")) return "cashier";
        if (text.Contains("deliver")) return "rider";
        if (text.Contains("customer")) return "customer";
        return "staff";
    }

    protected override async Task OnInitializedAsync()
    {
        await using var db = CreateContext();
        var allUsers = await db.Users
            .AsNoTracking()
            .OrderBy(u => u.UserName)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.UserName,
                u.Email
            })
            .ToListAsync();

        var roleRows = await (from ur in db.UserRoles
                              join r in db.Roles on ur.RoleId equals r.Id
                              where r.Name != null
                              select new { ur.UserId, RoleName = r.Name })
            .ToListAsync();

        var rolesByUser = roleRows
            .GroupBy(r => r.UserId)
            .ToDictionary(g => g.Key,
                g => string.Join(", ", g.Select(r => r.RoleName).Distinct()));

        Users = allUsers
            .Select(u =>
            {
                var displayName = string.IsNullOrWhiteSpace(u.FullName)
                    ? u.UserName ?? u.Email ?? u.Id
                    : u.FullName;
                var roleText = rolesByUser.TryGetValue(u.Id, out var roles) && roles.Length > 0
                    ? roles
                    : "No role";
                return new UserOption(u.Id, $"{displayName} ({roleText})");
            })
            .ToList();

        if (Users.Count > 0)
        {
            // Deep link from User Management: /ADM/UserMenuAccess?userId=…
            var requested = QueryHelpers.ParseQuery(new Uri(Navigation.Uri).Query)
                .TryGetValue("userId", out var raw) ? raw.ToString() : null;

            SelectedUserId = !string.IsNullOrWhiteSpace(requested)
                             && Users.Any(u => u.Id == requested)
                ? requested
                : Users[0].Id;

            await LoadSelectionAsync();
        }
    }

    private async Task OnUserChangedAsync()
    {
        await LoadSelectionAsync();
    }

    private async Task LoadSelectionAsync()
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(SelectedUserId))
        {
            SelectedUserRoles = Array.Empty<string>();
            Permissions = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            return;
        }

        await using var db = CreateContext();

        var exists = await db.Users.AnyAsync(u => u.Id == SelectedUserId);
        if (!exists)
        {
            ErrorMessage = "Selected user was not found.";
            return;
        }

        SelectedUserRoles = await (from ur in db.UserRoles
                                   join r in db.Roles on ur.RoleId equals r.Id
                                   where ur.UserId == SelectedUserId && r.Name != null
                                   select r.Name).ToListAsync();

        Permissions = await m_MenuAccess.GetEffectiveAsync(SelectedUserId, SelectedUserRoles);
    }

    private RestaurantDbConModel CreateContext()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbConModel>()
            .UseSqlServer(m_Config.GetConnectionString("DefaultConnection"))
            .Options;
        return new RestaurantDbConModel(options);
    }

    private bool IsAllowed(string key) => Permissions.TryGetValue(key, out var allowed) && allowed;

    private void SetPermission(string key, bool allowed)
    {
        Permissions[key] = allowed;
        SuccessMessage = string.Empty;
    }

    private void SelectAll()
    {
        foreach (var menu in AppMenus.All)
            Permissions[menu.Key] = true;
    }

    private void ClearAll()
    {
        foreach (var menu in AppMenus.All)
            Permissions[menu.Key] = false;
    }

    private async Task SaveAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            SuccessMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(SelectedUserId))
            {
                ErrorMessage = "Select a user first.";
                return;
            }

            await m_MenuAccess.SaveAsync(SelectedUserId, Permissions, await CurrentUserNameAsync());
            SuccessMessage = "Menu access saved. It takes effect on the next page navigation.";
        }
        catch (Exception ex)
        {
            ErrorMessage = "Could not save menu access. Please try again.";
            Console.Error.WriteLine(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ResetAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            SuccessMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(SelectedUserId))
            {
                ErrorMessage = "Select a user first.";
                return;
            }

            await m_MenuAccess.ResetAsync(SelectedUserId, await CurrentUserNameAsync());
            await LoadSelectionAsync();
            SuccessMessage = "Per-user overrides removed. Role defaults are active again.";
        }
        catch (Exception ex)
        {
            ErrorMessage = "Could not reset menu access. Please try again.";
            Console.Error.WriteLine(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public sealed record UserOption(string Id, string Display);
    public sealed record MenuGroupView(string Group, IReadOnlyList<MenuDefinition> Menus);
}
