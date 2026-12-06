using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.ADM;
using Restaurant.DataAccess.Ifaces.ACC;
using Restaurant.DataAccess.Ifaces.CHT;
using Restaurant.DataAccess.Ifaces.CUS;
using Restaurant.DataAccess.Ifaces.DLV;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.DataAccess.Ifaces.PAY;
using Restaurant.DataAccess.Managers.ADM;
using Restaurant.DataAccess.Managers.ACC;
using Restaurant.DataAccess.Managers.CHT;
using Restaurant.DataAccess.Managers.CUS;
using Restaurant.DataAccess.Managers.DLV;
using Restaurant.DataAccess.Managers.MENU;
using Restaurant.DataAccess.Managers.ORD;
using Restaurant.DataAccess.Managers.PAY;

namespace Restaurant.DataAccess.DependencyInjection;

/// <summary>Data DI — insert-only file.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddDataAccess(this IServiceCollection services, IConfiguration configuration)
    {
        // Factory handed to the managers so every operation gets its own short-lived context.
        // A single scoped DbContext lives for the whole Blazor Server circuit and is not thread-safe,
        // so concurrent operations (rapid clicks, timers, Task.Run) would otherwise throw
        // "A second operation was started on this context instance".
        services.AddDbContextFactory<RestaurantDbConModel>(options =>
            options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));

        // Scoped context required by ASP.NET Core Identity stores, created from the factory.
        // Do NOT also call AddDbContext here: registering both makes the singleton factory try to
        // resolve the scoped IDbContextOptionsConfiguration from the root provider, which throws
        // "Cannot resolve scoped service ... from root provider".
        services.AddScoped<RestaurantDbConModel>(sp =>
            sp.GetRequiredService<IDbContextFactory<RestaurantDbConModel>>().CreateDbContext());

        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
            })
            .AddEntityFrameworkStores<RestaurantDbConModel>()
            .AddDefaultTokenProviders();

        // SignInManager writes Identity.Application. Configure that same cookie instead of
        // registering a second, unrelated "Cookies" scheme in the web project.
        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/Security/Login";
            options.LogoutPath = "/Security/Logout";
            options.AccessDeniedPath = "/Security/AccessDenied";
            // Identity defaults to Always; the IIS Express profile runs over plain HTTP.
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        });

        // Module managers (one line per new module — insert only).
        services.AddScoped<IMNUCatalog, MNUCatalogManager>();
        services.AddScoped<IORDOrder, ORDOrderManager>();
        services.AddScoped<IPAYFinance, PAYFinanceManager>();
        services.AddScoped<IDLVDelivery, DLVDeliveryManager>();
        services.AddScoped<IADMAudit, ADMAuditManager>();
        services.AddScoped<IADMErrorLog, ADMErrorLogManager>();
        services.AddScoped<IADMUserMenu, ADMUserMenuManager>();
        services.AddScoped<ICUSCustomer, CUSCustomerManager>();
        services.AddScoped<IADMProjectDocument, ADMProjectDocumentManager>();
        services.AddScoped<ICHTChat, CHTChatManager>();
        services.AddScoped<IACCAccounts, ACCAccountsManager>();

        return services;
    }
}
