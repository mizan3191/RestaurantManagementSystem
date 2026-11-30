using Microsoft.AspNetCore.Components;
using Restaurant.Web.Auth;
using Restaurant.Web.Pages;

namespace Restaurant.Web.Pages.Security;

public partial class Logout(NavigationManager navigation) : SecurityPage
{
    protected override void OnInitialized()
    {
        // Sign-out sets a cookie too, so it has to go through the HTTP endpoint.
        navigation.NavigateTo(AuthEndpoints.LogoutPath, forceLoad: true);
    }
}
