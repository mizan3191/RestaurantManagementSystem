using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.Domain.ADM;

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
            UserManager<ApplicationUser> userManager,
            IDbContextFactory<RestaurantDbConModel> contextFactory) =>
        {
            // UseAntiforgery() validates the hidden __RequestVerificationToken field posted by Login.razor.
            var form = await context.Request.ReadFormAsync();
            var email = form["email"].ToString().Trim();
            var password = form["password"].ToString();
            var rememberMe = form.ContainsKey("rememberMe");

            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
            {
                await WriteAuditAsync(contextFactory, email, "LoginFailed", null, "Unknown email");
                return Results.Redirect("/Security/Login?error=invalid");
            }

            var result = await signInManager.PasswordSignInAsync(
                user, password, rememberMe, lockoutOnFailure: true);

            if (result.IsLockedOut)
            {
                await WriteAuditAsync(contextFactory, user.Id, "LoginLockedOut", user.UserName, "Account locked");
                return Results.Redirect("/Security/Login?error=locked");
            }

            if (result.RequiresTwoFactor)
                return Results.Redirect("/Security/Login?error=twofactor");

            if (result.IsNotAllowed)
            {
                await WriteAuditAsync(contextFactory, user.Id, "LoginNotAllowed", user.UserName, "Sign-in not allowed");
                return Results.Redirect("/Security/Login?error=notallowed");
            }

            if (!result.Succeeded)
            {
                await WriteAuditAsync(contextFactory, user.Id, "LoginFailed", user.UserName, "Invalid password");
                return Results.Redirect("/Security/Login?error=invalid");
            }

            await WriteAuditAsync(contextFactory, user.Id, "Login", user.UserName, "Successful login");
            return Results.Redirect("/");
        });

        endpoints.MapGet(LogoutPath, async (
            HttpContext context,
            SignInManager<ApplicationUser> signInManager,
            IDbContextFactory<RestaurantDbConModel> contextFactory) =>
        {
            var user = await signInManager.UserManager.GetUserAsync(context.User);
            await signInManager.SignOutAsync();
            await WriteAuditAsync(contextFactory, user?.Id ?? string.Empty, "Logout", user?.UserName, "Successful logout");
            return Results.Redirect("/Security/Login");
        });

        return endpoints;
    }

    private static async Task WriteAuditAsync(
        IDbContextFactory<RestaurantDbConModel> contextFactory,
        string entityId,
        string action,
        string? userId,
        string? newValues)
    {
        try
        {
            await using var db = await contextFactory.CreateDbContextAsync();
            db.ADM_AuditLogs.Add(new ADM_AuditLog
            {
                EntityName = "User",
                EntityId = entityId,
                Action = action,
                NewValues = newValues,
                UserId = userId,
                Timestamp = DateTime.Now,
                RecordedOn = DateTime.Now,
                RecordedBy = userId ?? "system"
            });
            await db.SaveChangesAsync();
        }
        catch
        {
            // Never let audit logging break the authentication flow.
        }
    }
}