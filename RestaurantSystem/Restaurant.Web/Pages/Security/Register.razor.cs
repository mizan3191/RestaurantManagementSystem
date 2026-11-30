using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;
using Restaurant.Common;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.CUS;
using Restaurant.Domain.CUS;

namespace Restaurant.Web.Pages.Security;

public partial class Register(
    UserManager<ApplicationUser> users,
    ICUSCustomer customers,
    NavigationManager navigation,
    IDbLogger logger) : ComponentBase
{
    private readonly UserManager<ApplicationUser> m_Users = users;
    private readonly ICUSCustomer m_Customers = customers;
    private readonly NavigationManager m_Navigation = navigation;
    private readonly IDbLogger m_Log = logger;

    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public bool IsBusy { get; set; }

    private async Task RegisterAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;

            if (Password != ConfirmPassword)
            {
                ErrorMessage = "Passwords do not match.";
                return;
            }

            var user = new ApplicationUser
            {
                UserName = Email,
                Email = Email,
                EmailConfirmed = true,
                FullName = FullName
            };

            var result = await m_Users.CreateAsync(user, Password);
            if (!result.Succeeded)
            {
                ErrorMessage = string.Join("; ", result.Errors.Select(e => e.Description));
                return;
            }

            var roleResult = await m_Users.AddToRoleAsync(user, AppConstants.Customer);
            if (!roleResult.Succeeded)
                m_Log.Warning($"Customer role was not assigned to {Email}: " +
                    string.Join("; ", roleResult.Errors.Select(e => e.Description)));

            m_Customers.SaveProfile(new CUS_CustomerProfile
            {
                UserId = user.Id,
                Phone = Phone,
                Address = Address,
                IsActive = true,
                RecordedBy = Email,
                RecordedOn = DateTime.Now
            });

            // Sign-in writes a cookie and must happen on a real HTTP request (see AuthEndpoints).
            m_Navigation.NavigateTo(
                $"{Navigator.Login}?registered=1&email={Uri.EscapeDataString(Email)}",
                forceLoad: true);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(Email, ex.ToString());
            ErrorMessage = "Could not create the account. Please try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
