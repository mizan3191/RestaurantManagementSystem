using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.ADM;
using Restaurant.DataAccess.Ifaces.CUS;
using Restaurant.DataAccess.Ifaces.DLV;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.DataAccess.Ifaces.PAY;
using Restaurant.DataAccess.Managers.ADM;
using Restaurant.DataAccess.Managers.CUS;
using Restaurant.DataAccess.Managers.DLV;
using Restaurant.DataAccess.Managers.MENU;
using Restaurant.DataAccess.Managers.ORD;
using Restaurant.DataAccess.Managers.PAY;
using Restaurant.DataAccess.Mapping;

namespace Restaurant.DataAccess.DependencyInjection;

/// <summary>Data DI — insert-only file.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddDataAccess(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<RestaurantDbConModel>(options =>
            options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));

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

        services.AddAutoMapper(cfg => cfg.AddMaps(typeof(MappingProfile).Assembly));

        // Module managers (one line per new module — insert only).
        services.AddScoped<IMNUCatalog, MNUCatalogManager>();
        services.AddScoped<IORDOrder, ORDOrderManager>();
        services.AddScoped<IPAYFinance, PAYFinanceManager>();
        services.AddScoped<IDLVDelivery, DLVDeliveryManager>();
        services.AddScoped<IADMAudit, ADMAuditManager>();
        services.AddScoped<IADMUserMenu, ADMUserMenuManager>();
        services.AddScoped<ICUSCustomer, CUSCustomerManager>();

        return services;
    }
}
