using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.Components;

namespace Restaurant.Web.Pages.Security;

public partial class Login(
    IAntiforgery antiforgery,
    IHttpContextAccessor httpContext,
    NavigationManager navigation) : ComponentBase
{
    public string Email { get; set; } = string.Empty;
    public bool RememberMe { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public string Notice { get; set; } = string.Empty;
    public string RequestToken { get; private set; } = string.Empty;
    public string ReturnUrl { get; private set; } = "/";

    protected override void OnInitialized()
    {
        // The form posts to /auth/login, which sets the Identity cookie on a normal HTTP response.
        // The token must be created during prerender, while an HttpContext is still available.
        var context = httpContext.HttpContext;
        if (context is not null)
            RequestToken = antiforgery.GetAndStoreTokens(context).RequestToken ?? string.Empty;

        var query = QueryHelpers.ParseQuery(new Uri(navigation.Uri).Query);
        if (query.TryGetValue("email", out var email))
            Email = email.ToString();

        if (query.TryGetValue("returnUrl", out var returnUrl))
        {
            var value = returnUrl.ToString();
            if (Uri.TryCreate(value, UriKind.Relative, out _))
                ReturnUrl = value;
        }

        ErrorMessage = query.TryGetValue("error", out var error)
            ? error.ToString() switch
            {
                "invalid" => "Invalid email or password.",
                "locked" => "This account is temporarily locked. Please try again later.",
                "twofactor" => "Two-factor authentication is not available for this account.",
                "notallowed" => "This account is not allowed to sign in.",
                "failed" => "Sign-in failed.",
                _ => string.Empty
            }
            : string.Empty;

        if (query.ContainsKey("registered"))
            Notice = "Account created. Sign in to continue.";
    }
}
