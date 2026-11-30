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
            SelectedUserId = Users[0].Id;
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
}
