using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Restaurant.Common;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.CUS;
using Restaurant.Domain.CUS;
using Restaurant.Web.Pages;

namespace Restaurant.Web.Pages.Security;

public partial class Register(
    UserManager<ApplicationUser> users,
    ICUSCustomer customers,
    NavigationManager navigation,
    IDbLogger logger) : SecurityPage
{
    private readonly UserManager<ApplicationUser> m_Users = users;
    private readonly ICUSCustomer m_Customers = customers;
    private readonly NavigationManager m_Navigation = navigation;
    private readonly IDbLogger m_Log = logger;
    private bool m_IsAuthenticated;

    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string? Landmark { get; set; }

    public IReadOnlyList<string> AvailableRoles { get; private set; } = new[] { AppConstants.Customer };
    public string SelectedRole { get; set; } = AppConstants.Customer;
    public bool CanChooseRole => AvailableRoles.Count > 1;

    public string ErrorMessage { get; set; } = string.Empty;
    public string SuccessMessage { get; set; } = string.Empty;
    public bool IsBusy { get; set; }

    private string m_ReturnUrl = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        var query = QueryHelpers.ParseQuery(new Uri(m_Navigation.Uri).Query);
        if (query.TryGetValue("returnUrl", out var returnUrl))
        {
            var value = returnUrl.ToString();
            if (Uri.TryCreate(value, UriKind.Relative, out _) && value.StartsWith('/') && !value.StartsWith("//"))
                m_ReturnUrl = value;
        }

        var state = await AuthenticationState.GetAuthenticationStateAsync();
        m_IsAuthenticated = state.User?.Identity?.IsAuthenticated == true;
        if (!m_IsAuthenticated) return;

        // Admin can create every role; Manager can create team roles except Admin.
        if (await IsInRoleAsync(AppConstants.Admin))
            AvailableRoles = AppConstants.Roles;
        else if (await IsInRoleAsync(AppConstants.Manager))
            AvailableRoles = new[] { AppConstants.Manager, AppConstants.Cashier,
                AppConstants.DeliveryMan, AppConstants.Customer };
    }

    private async Task RegisterAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            SuccessMessage = string.Empty;

            if (Password != ConfirmPassword)
            {
                ErrorMessage = "Passwords do not match.";
                return;
            }

            if (!AvailableRoles.Contains(SelectedRole))
            {
                ErrorMessage = "You are not allowed to create that role.";
                return;
            }

            var creator = await CurrentUserNameAsync();
            var recordedBy = m_IsAuthenticated ? creator : Email;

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

            var roleResult = await m_Users.AddToRoleAsync(user, SelectedRole);
            if (!roleResult.Succeeded)
            {
                await m_Users.DeleteAsync(user);
                ErrorMessage = "Role could not be assigned: " +
                    string.Join("; ", roleResult.Errors.Select(e => e.Description));
                return;
            }

            m_Customers.SaveProfile(new CUS_CustomerProfile
            {
                UserId = user.Id,
                Phone = Phone,
                Address = Address,
                Landmark = Landmark,
                IsActive = true,
                RecordedBy = recordedBy,
                RecordedOn = DateTime.Now
            });

            if (m_IsAuthenticated)
            {
                SuccessMessage = $"Account created: {Email} ({SelectedRole}).";
                ClearForm();
                return;
            }

            // Anonymous self-registration goes to sign-in with a success hint (preserving returnUrl if set).
            var loginUrl = $"{Navigator.Login}?registered=1&email={Uri.EscapeDataString(Email)}";
            if (!string.IsNullOrWhiteSpace(m_ReturnUrl))
                loginUrl += $"&returnUrl={Uri.EscapeDataString(m_ReturnUrl)}";

            m_Navigation.NavigateTo(loginUrl, forceLoad: true);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(Email, ex.ToString(), CurrentPath);
            ErrorMessage = "Could not create the account. Please try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ClearForm()
    {
        FullName = string.Empty;
        Email = string.Empty;
        Password = string.Empty;
        ConfirmPassword = string.Empty;
        Phone = string.Empty;
        Address = string.Empty;
        Landmark = null;
        SelectedRole = AppConstants.Customer;
    }
}
