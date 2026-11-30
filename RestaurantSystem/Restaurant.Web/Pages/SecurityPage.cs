using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace Restaurant.Web.Pages;

/// <summary>
/// Base class for every page model (same role as the Beraten SecurityPage).
/// </summary>
public abstract class SecurityPage : ComponentBase
{
    [Inject]
    protected AuthenticationStateProvider AuthenticationState { get; set; } = default!;

    protected async Task<string> CurrentUserNameAsync()
    {
        var state = await AuthenticationState.GetAuthenticationStateAsync();
        return state.User?.Identity?.Name ?? "anonymous";
    }

    protected async Task<bool> IsInRoleAsync(string role)
    {
        var state = await AuthenticationState.GetAuthenticationStateAsync();
        return state.User?.IsInRole(role) ?? false;
    }

    protected async Task<string> CurrentUserIdAsync()
    {
        var state = await AuthenticationState.GetAuthenticationStateAsync();
        return state.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
    }
}
