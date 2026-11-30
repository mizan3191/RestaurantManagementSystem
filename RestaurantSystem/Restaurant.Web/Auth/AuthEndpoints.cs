using Microsoft.AspNetCore.Identity;
using Restaurant.DataAccess.DbModel;

namespace Restaurant.Web.Auth;

/// <summary>
/// ASP.NET Identity writes cookies on the HTTP response. A Blazor Server circuit has
/// already sent that response, so sign-in/sign-out must happen on a real HTTP request.
/// </summary>
public static class AuthEndpoints
{
    public const string LoginPath = "/auth/login";
    public const string LogoutPath = "/auth/logout";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(LoginPath, async (
            HttpContext context,
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager) =>
        {
            // UseAntiforgery() validates the hidden __RequestVerificationToken field posted by Login.razor.
            var form = await context.Request.ReadFormAsync();
            var email = form["email"].ToString().Trim();
            var password = form["password"].ToString();
            var rememberMe = form.ContainsKey("rememberMe");

            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
                return Results.Redirect("/Security/Login?error=invalid");

            var result = await signInManager.PasswordSignInAsync(
                user, password, rememberMe, lockoutOnFailure: true);

            if (result.IsLockedOut)
                return Results.Redirect("/Security/Login?error=locked");

            if (result.RequiresTwoFactor)
                return Results.Redirect("/Security/Login?error=twofactor");

            if (result.IsNotAllowed)
                return Results.Redirect("/Security/Login?error=notallowed");

            if (!result.Succeeded)
                return Results.Redirect("/Security/Login?error=invalid");

            return Results.Redirect("/");
        });

        endpoints.MapGet(LogoutPath, async (
            SignInManager<ApplicationUser> signInManager) =>
        {
            await signInManager.SignOutAsync();
            return Results.Redirect("/Security/Login");
        });

        return endpoints;
    }
}
