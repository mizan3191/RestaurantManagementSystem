using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using FluentValidation;
using Restaurant.Common;
using Restaurant.DataAccess.DependencyInjection;
using Restaurant.Web;
using Restaurant.Web.Auth;
using Restaurant.Web.Data;
using Restaurant.Web.Hubs;
using Restaurant.Web.Models;
using Restaurant.Web.Services;
using Restaurant.Web.Validators;
using Serilog;
using WebDbLogger = Restaurant.Web.Data.DbLogger;

var builder = WebApplication.CreateBuilder(args);

// Required when running from build output outside the Development environment.
builder.WebHost.UseStaticWebAssets();

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File(Path.Combine(builder.Environment.ContentRootPath, "logs", "rms-.log"), rollingInterval: RollingInterval.Day)
    .CreateLogger();
builder.Host.UseSerilog();

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddAntiforgery();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSignalR();

builder.Services.AddDataAccess(builder.Configuration);
builder.Services.AddScoped<IDbLogger, WebDbLogger>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<CustomerCart>();
builder.Services.AddScoped<IMenuAccessService, MenuAccessService>();
builder.Services.Configure<AiSettings>(builder.Configuration.GetSection("AI"));
builder.Services.AddHttpClient("ai", client =>
    client.Timeout = TimeSpan.FromSeconds(
        builder.Configuration.GetValue<int?>("AI:TimeoutSeconds") ?? 30));
builder.Services.AddScoped<IAiAnalyticsService, AiAnalyticsService>();
builder.Services.AddScoped<IValidator<Restaurant.Domain.MENU.MNU_Product>, ProductEditValidator>();
builder.Services.AddScoped<IValidator<Restaurant.Domain.ORD.ORD_Order>, OrderNewValidator>();
builder.Services.AddScoped<Radzen.DialogService>();
builder.Services.AddScoped<Radzen.NotificationService>();
builder.Services.AddScoped<Radzen.TooltipService>();
builder.Services.AddScoped<Radzen.ContextMenuService>();

// Keep one cookie scheme: the one SignInManager signs into. A separate "Cookies"
// scheme here silently discards the identity cookie after a page reload.
builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                System.Text.Encoding.UTF8.GetBytes(
                    builder.Configuration["Jwt:Key"] ?? "REPLACE_WITH_A_LONG_RANDOM_SECRET_KEY_12345"))
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ManagerOnly", policy => policy.RequireRole(AppConstants.Admin, AppConstants.Manager));
    options.AddPolicy("CashierOrAbove", policy =>
        policy.RequireRole(AppConstants.Admin, AppConstants.Manager, AppConstants.Cashier));
    options.AddPolicy("DeliveryManOnly", policy =>
        policy.RequireRole(AppConstants.Admin, AppConstants.DeliveryMan));
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();
app.UseAuthentication();
app.UseAuthorization();

await DbInitializer.SeedAsync(app.Services, app.Logger);

app.MapAuthEndpoints();
app.MapDocumentImageEndpoint();
app.MapProductImageEndpoint();
app.MapHub<KitchenHub>("/kitchenHub");
app.MapHub<ChatHub>("/chatHub");
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
