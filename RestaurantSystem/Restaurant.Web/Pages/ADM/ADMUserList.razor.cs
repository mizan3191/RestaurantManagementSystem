using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Restaurant.Common;
using Restaurant.DataAccess.DbModel;

namespace Restaurant.Web.Pages.ADM;

public partial class ADMUserList(
    UserManager<ApplicationUser> users,
    IDbContextFactory<RestaurantDbConModel> contextFactory,
    IDbLogger logger) : SecurityPage
{
    private readonly UserManager<ApplicationUser> m_Users = users;
    private readonly IDbContextFactory<RestaurantDbConModel> m_ContextFactory = contextFactory;
    private readonly IDbLogger m_Log = logger;

    public IList<UserRow> Users { get; set; } = new List<UserRow>();
    /// <summary>Subset of <see cref="Users"/> holding the Customer role only.</summary>
    public IList<UserRow> CustomerUsers { get; set; } = new List<UserRow>();
    public IReadOnlyList<string> AllRoles { get; private set; } = Array.Empty<string>();

    public string NewFullName { get; set; } = string.Empty;
    public string NewEmail { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string NewRole { get; set; } = AppConstants.Cashier;

    public string ErrorMessage { get; set; } = string.Empty;
    public string SuccessMessage { get; set; } = string.Empty;
    public bool IsBusy { get; set; }
    public string BusyUserId { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        AllRoles = AppConstants.Roles;
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        try
        {
            // Use a fresh context per operation. UserManager/the scoped Identity context is shared
            // for the whole Blazor circuit and is not thread-safe, which caused
            // "A second operation was started on this context instance".
            await using var db = await m_ContextFactory.CreateDbContextAsync();

            var list = await db.Users
                .AsNoTracking()
                .OrderBy(u => u.UserName)
                .ToListAsync();

            var roleRows = await (from ur in db.UserRoles
                                  join r in db.Roles on ur.RoleId equals r.Id
                                  where r.Name != null
                                  select new { ur.UserId, RoleName = r.Name })
                .AsNoTracking()
                .ToListAsync();

            var rolesByUser = roleRows
                .GroupBy(r => r.UserId)
                .ToDictionary(g => g.Key,
                    g => string.Join(", ", g.Select(r => r.RoleName).Distinct()));

            // Users holding the Customer role, regardless of any other roles they may have.
            var customerIds = roleRows
                .Where(r => string.Equals(r.RoleName, AppConstants.Customer, StringComparison.OrdinalIgnoreCase))
                .Select(r => r.UserId)
                .ToHashSet(StringComparer.Ordinal);

            var now = DateTimeOffset.UtcNow;
            var rows = new List<UserRow>();
            foreach (var u in list)
            {
                var locked = u.LockoutEnabled && u.LockoutEnd is { } end && end > now;

                rows.Add(new UserRow
                {
                    Id = u.Id,
                    UserName = u.UserName ?? string.Empty,
                    FullName = string.IsNullOrWhiteSpace(u.FullName)
                        ? u.Email ?? u.UserName ?? u.Id
                        : u.FullName,
                    Email = u.Email ?? string.Empty,
                    Roles = rolesByUser.TryGetValue(u.Id, out var roles) && roles.Length > 0
                        ? roles
                        : "No role",
                    IsLocked = locked,
                    IsCustomer = customerIds.Contains(u.Id),
                    AccessFailedCount = u.AccessFailedCount
                });
            }

            Users = rows;
            CustomerUsers = rows.Where(r => r.IsCustomer).ToList();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load users. Please try again.";
        }
    }

    private async Task ToggleLockAsync(UserRow row)
    {
        try
        {
            IsBusy = true;
            BusyUserId = row.Id;
            ErrorMessage = string.Empty;
            SuccessMessage = string.Empty;

            await using var db = await m_ContextFactory.CreateDbContextAsync();
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == row.Id);
            if (user is null)
            {
                ErrorMessage = "User not found.";
                return;
            }

            if (row.IsLocked)
            {
                user.LockoutEnd = null;
                user.AccessFailedCount = 0;
            }
            else
            {
                user.LockoutEnabled = true;
                user.LockoutEnd = DateTimeOffset.MaxValue;
            }

            await db.SaveChangesAsync();

            await LoadAsync();
            SuccessMessage = $"{row.UserName} is now {(row.IsLocked ? "unlocked" : "locked")}.";
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not change the lock status. Please try again.";
        }
        finally
        {
            IsBusy = false;
            BusyUserId = string.Empty;
        }
    }

    private async Task CreateAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            SuccessMessage = string.Empty;

            var email = NewEmail.Trim();
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(NewPassword))
            {
                ErrorMessage = "Email and password are required.";
                return;
            }

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = string.IsNullOrWhiteSpace(NewFullName) ? null : NewFullName.Trim()
            };

            var created = await m_Users.CreateAsync(user, NewPassword);
            if (!created.Succeeded)
            {
                ErrorMessage = string.Join("; ", created.Errors.Select(e => e.Description));
                return;
            }

            var assignedRole = NewRole;
            if (!string.IsNullOrWhiteSpace(assignedRole))
            {
                var roleResult = await m_Users.AddToRoleAsync(user, assignedRole);
                if (!roleResult.Succeeded)
                {
                    await m_Users.DeleteAsync(user);
                    ErrorMessage = "Role could not be assigned: " +
                        string.Join("; ", roleResult.Errors.Select(e => e.Description));
                    return;
                }
            }

            NewFullName = string.Empty;
            NewEmail = string.Empty;
            NewPassword = string.Empty;
            NewRole = AppConstants.Cashier;

            await LoadAsync();
            SuccessMessage = $"Account created: {email} ({assignedRole}).";
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not create the account. Please try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public sealed record UserRow
    {
        public string Id { get; init; } = string.Empty;
        public string UserName { get; init; } = string.Empty;
        public string FullName { get; init; } = string.Empty;
        public string Email { get; init; } = string.Empty;
        public string Roles { get; init; } = string.Empty;
        public bool IsLocked { get; init; }
        public bool IsCustomer { get; init; }
        public int AccessFailedCount { get; init; }
    }
}