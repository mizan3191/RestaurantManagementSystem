# Restaurant Management System — Complete Project Blueprint

> **Stack:** ASP.NET Core 10 · Blazor Server · Entity Framework Core · SQL Server · Bootstrap · Radzen.Blazor · SignalR · Serilog · FluentValidation · AutoMapper

---

## 1. Solution Structure

```
RestaurantSystem/
├── Restaurant.slnx                  ← XML-only solution file
├── Restaurant.Common/               ← Shared utilities, constants, interfaces
├── Restaurant.Domain/               ← Entities + DTOs only (no EF, no logic)
├── Restaurant.DataAccess/           ← DbContext, Identity, managers, DI, migrations
└── Restaurant.Web/                  ← Blazor Server UI, auth, hubs, validators, pages
```

### Project References
```
Restaurant.Web
  └── Restaurant.DataAccess
        └── Restaurant.Domain
              └── (no refs)
        └── Restaurant.Common
              └── (no refs)
```

---

## 2. Solution File

**`Restaurant.slnx`** — New XML-only format (not `.sln`):
```xml
<Solution>
  <Project Path="Restaurant.Common/Restaurant.Common.csproj" />
  <Project Path="Restaurant.DataAccess/Restaurant.DataAccess.csproj" />
  <Project Path="Restaurant.Domain/Restaurant.Domain.csproj" />
  <Project Path="Restaurant.Web/Restaurant.Web.csproj" />
</Solution>
```

---

## 3. Project Files (.csproj)

### Restaurant.Common.csproj
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
```

### Restaurant.Domain.csproj
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
```

### Restaurant.DataAccess.csproj
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Restaurant.Domain\Restaurant.Domain.csproj" />
    <ProjectReference Include="..\Restaurant.Common\Restaurant.Common.csproj" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" Version="10.0.14" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" Version="10.0.14" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.14">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
    <PackageReference Include="AutoMapper" Version="16.3.0" />
    <PackageReference Include="System.Security.Cryptography.Pkcs" Version="10.0.15" />
  </ItemGroup>
</Project>
```

### Restaurant.Web.csproj
```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <NuGetAudit>false</NuGetAudit>
    <WarningsNotAsErrors>NU1900;NU1902;NU1903;NU1510</WarningsNotAsErrors>
    <NoWarn>$(NoWarn);NU1900;NU1902;NU1903;NU1510</NoWarn>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\Restaurant.DataAccess\Restaurant.DataAccess.csproj" />
    <ProjectReference Include="..\Restaurant.Domain\Restaurant.Domain.csproj" />
    <ProjectReference Include="..\Restaurant.Common\Restaurant.Common.csproj" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="FluentValidation.AspNetCore" Version="11.3.0" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.14">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.EntityFrameworkCore.Tools" Version="10.0.14">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" Version="10.0.14" />
    <PackageReference Include="Microsoft.AspNetCore.SignalR.Client" Version="10.0.14" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" Version="10.0.14" />
    <PackageReference Include="Radzen.Blazor" Version="13.4.1" />
    <PackageReference Include="System.Security.Cryptography.Pkcs" Version="10.0.15" />
    <PackageReference Include="Serilog.AspNetCore" Version="9.0.0" />
    <PackageReference Include="Serilog.Sinks.Console" Version="6.0.0" />
    <PackageReference Include="Serilog.Sinks.File" Version="6.0.0" />
  </ItemGroup>
</Project>
```

---

## 4. Restaurant.Common Layer

### File Structure
```
Restaurant.Common/
├── AppConstants.cs      ← Roles, seed credentials, company branding
├── AppMenus.cs          ← Sidebar menu definitions + permission defaults
├── DbLogger.cs          ← Base file logger
├── IDbLogger.cs         ← Logger interface
└── TimeZoneUtility.cs   ← DateTime helpers
```

### AppConstants.cs
Defines roles, default admin credentials, and company info.
```csharp
namespace Restaurant.Common;

public static class AppConstants
{
    // Roles — also used by ASP.NET Identity
    public const string Admin       = "Admin";
    public const string Manager     = "Manager";
    public const string Cashier     = "Cashier";
    public const string Customer    = "Customer";
    public const string DeliveryMan = "DeliveryMan";

    public static readonly string[] Roles =
        { Admin, Manager, Cashier, Customer, DeliveryMan };

    // Seed credentials — override via env vars in production
    public const string DefaultAdminEmail    = "admin@rms.local";
    public const string DefaultAdminPassword = "Admin@123";

    public const decimal DefaultCashierDiscountPercent = 10m;

    // Invoice/branding
    public const string CompanyName         = "Arvex";
    public const string CompanyTagline      = "Restaurant & Takeaway";
    public const string CompanyAddress      = "Netrakona, Bangladesh";
    public const string CompanyPhone        = "";
    public const string InvoiceFooterMessage = "Thank you for choosing Arvex!";
}
```

### AppMenus.cs — Sidebar Menu System

**MenuDefinition** carries: `Key`, `Group`, `Label`, `Path`, `DefaultRoles[]`, `Aliases[]`.

`AppMenus.All` is a static list of all `MenuDefinition` entries. The sidebar reads this list, filtered through `IMenuAccessService.GetVisibleMenusAsync()`.

```csharp
public static class AppMenus
{
    // Keys (constants)
    public const string CategoryList   = "MENU.CategoryList";
    public const string ProductList    = "MENU.ProductList";
    public const string OrderNew       = "ORD.OrderNew";
    public const string OrderList      = "ORD.OrderList";
    // ... one constant per menu item

    public static readonly IReadOnlyList<MenuDefinition> All = new[]
    {
        new MenuDefinition(CategoryList, "MENU", "Categories",
            "/MENU/CategoryList", s_Manager, new[] { "/MENU/CategoryEdit" }),
        // ...
    };

    // FindByPath — matches a URL to its MenuDefinition (including edit/detail aliases)
    public static MenuDefinition? FindByPath(string? uri) { ... }
}
```

**Groups used in the sidebar:**
| Group key | Label shown |
|---|---|
| `MENU` | Menu & Catalog |
| `ORDERS` | Orders & Kitchen |
| `ONLINE` | Online Store |
| `FINANCE` | Finance |
| `ADMIN` | Administration |

### IDbLogger.cs
```csharp
public interface IDbLogger
{
    void CriticalEntry(string? userName, string exception, string? requestPath = null);
}
```

### DbLogger.cs (Common base)
Writes to daily rolling file `logs/rms-yyyyMMdd.log`. Web layer overrides `CriticalEntry` to also persist to `ADM_ErrorLogs` DB table.

---

## 5. Restaurant.Domain Layer

### File Structure
```
Restaurant.Domain/
├── Global.cs             ← IRecordedEntity interface + all enums
├── ADM/
│   ├── ADM_AuditLog.cs
│   ├── ADM_ErrorLog.cs
│   └── ADM_UserMenuPermission.cs
├── CHT/
│   └── CHT_Chat.cs       ← CHT_Conversation, CHT_Message
├── CUS/
│   └── CUS_CustomerProfile.cs
├── DLV/
│   └── DLV_DeliveryMan.cs
├── MENU/
│   └── MNU_Catalog.cs    ← Category, Product, ProductSize, Addon, SetMenu, SetMenuItem
├── ORD/
│   └── ORD_Order.cs      ← Table, Order, OrderItem, OrderStatusHistory
└── PAY/
    └── PAY_Finance.cs    ← Payment, Discount
```

### Module Prefix Convention
Every entity name starts with its module prefix:
```
ADM_  → Administration
CHT_  → Chat
CUS_  → Customer
DLV_  → Delivery
MNU_  → Menu/Catalog
ORD_  → Orders
PAY_  → Payments
```

### Global.cs — IRecordedEntity + Enums

**Every persisted entity implements `IRecordedEntity`:**
```csharp
public interface IRecordedEntity
{
    int Id { get; set; }
    string? RecordedBy { get; set; }
    DateTime RecordedOn { get; set; }
    bool IsActive { get; set; }         // soft-delete flag
}
```

**Enums defined globally:**
```csharp
public enum OrderType    { DineIn=1, Parcel=2, Delivery=3 }
public enum OrderStatus  { Pending=1, Confirmed=2, Preparing=3, Ready=4,
                           OutForDelivery=5, Delivered=6, Completed=7, Cancelled=8 }
public enum PaymentStatus{ Unpaid=1, Partial=2, Paid=3, Refunded=4 }
public enum PaymentMethod{ Cash=1, Card=2, Online=3, Split=4 }
public enum DiscountType { Percentage=1, Fixed=2 }
public enum DiscountScope{ Order=1, Product=2, SetMenu=3 }
public enum MessageSender{ Customer=1, Staff=2 }
public enum MessageStatus{ Sent=1, Received=2 }
```

### Entity Pattern
```csharp
// Entity
public class MNU_Product : IRecordedEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int CategoryId { get; set; }
    public bool HasSize { get; set; }
    public byte[]? ImageData { get; set; }          // image stored in DB
    public string? ImageContentType { get; set; }
    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }

    public MNU_Category? Category { get; set; }     // navigation property
}

// List DTO — no image bytes, only display fields
public class MNU_ProductListDTO
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public bool HasSize { get; set; }
    public bool HasImage { get; set; }
    public bool IsActive { get; set; }
}
```

**Rules:**
- Entities live in `Restaurant.Domain` with no EF or logic dependencies.
- DTOs (list views) are lightweight — no byte arrays, no navigation properties.
- Full entities are only loaded when editing a single record.
- All money/quantity fields use `decimal`, never `float` or `double`.

---

## 6. Restaurant.DataAccess Layer

### File Structure
```
Restaurant.DataAccess/
├── DbModel/
│   ├── ApplicationUser.cs          ← Extends IdentityUser (FullName, RefreshToken)
│   └── RestaurantDbConModel.cs     ← EF Core DbContext
├── DependencyInjection/
│   └── DependencyInjection.cs      ← All service registrations
├── Ifaces/
│   ├── ADM/  IADMAudit.cs, IADMErrorLog.cs, IADMUserMenu.cs, IADMProjectDocument.cs
│   ├── CHT/  ICHTChat.cs
│   ├── CUS/  ICUSCustomer.cs
│   ├── DLV/  IDLVDelivery.cs
│   ├── MENU/ IMNUCatalog.cs
│   ├── ORD/  IORDOrder.cs
│   └── PAY/  IPAYFinance.cs
├── Managers/
│   ├── Common/ BaseDataManager.cs  ← All managers inherit this
│   ├── ADM/    ADMAuditManager.cs, ADMErrorLogManager.cs, ADMUserMenuManager.cs,
│   │           ADMProjectDocumentManager.cs
│   ├── CHT/    CHTChatManager.cs
│   ├── CUS/    CUSCustomerManager.cs
│   ├── DLV/    DLVDeliveryManager.cs
│   ├── MENU/   MNUCatalogManager.cs
│   ├── ORD/    ORDOrderManager.cs
│   └── PAY/    PAYFinanceManager.cs
├── Mapping/
│   └── MappingProfile.cs           ← AutoMapper
├── Migrations/                     ← EF migrations
└── Misc/
    └── StoredProcedures.sql        ← SQL Server SPs (run manually)
```

### ApplicationUser.cs
```csharp
using Microsoft.AspNetCore.Identity;

public class ApplicationUser : IdentityUser
{
    public string? FullName { get; set; }
    public string? RefreshToken { get; set; }
    public DateTime? RefreshTokenExpiryTime { get; set; }
}
```

### RestaurantDbConModel.cs — DbContext
Inherits `IdentityDbContext<ApplicationUser>`. All `DbSet<>` properties are grouped by module with comments. `OnModelCreating` defines:
- FK relationships with `DeleteBehavior`
- Unique indexes (OrderNumber, UserId+MenuKey, etc.)
- Decimal precision rule applied to all decimal columns:
```csharp
foreach (var entityType in modelBuilder.Model.GetEntityTypes())
    foreach (var property in entityType.GetProperties()
        .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
        property.SetColumnType("decimal(18,2)");
```

### BaseDataManager.cs — All managers inherit this

**Constructor:**
```csharp
public abstract class BaseDataManager
{
    private readonly IDbContextFactory<RestaurantDbConModel> _contextFactory;

    public BaseDataManager(IDbContextFactory<RestaurantDbConModel> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    protected RestaurantDbConModel NewContext() => _contextFactory.CreateDbContext();
}
```

**Why `IDbContextFactory`?**
Blazor Server keeps a scoped `DbContext` alive for the whole user circuit. Concurrent operations (timers, rapid clicks) would throw "A second operation was started on this context instance." Each manager call creates a fresh short-lived context via `NewContext()`.

**Helper methods available:**
```csharp
protected T? FindEntity<T>(int primaryKey) where T : class
protected T? GetEntityFirstRowData<T>(Expression<Func<T, bool>> predicate) where T : class
protected IList<T> GetEntityListData<T>(Expression<Func<T, bool>> predicate) where T : class
protected IList<T> GetEntityListData<T>() where T : class
protected IList<T> GetAllEntitiesNoTracking<T>() where T : class
protected IList<T> GetListData<T>(string sql) where T : new()   // raw ADO reader for SPs
protected bool AddUpdateEntity<T>(T entity, bool keepDettached = true) where T : class
protected int AddEntity<T>(T entity, bool keepDettached = true) where T : class
protected bool UpdateEntity<T>(T entity, bool keepDettached = true) where T : class
protected bool RemoveEntity<T>(int id) where T : class
protected void WriteAuditLog(string entityName, string entityId, string action,
    string? oldValues, string? newValues, string? userId = null)
protected string GetNextOrderNumber()
```

### Manager Pattern
```csharp
public class MNUCatalogManager : BaseDataManager, IMNUCatalog
{
    public MNUCatalogManager(IDbContextFactory<RestaurantDbConModel> contextFactory)
        : base(contextFactory) { }

    #region Category

    public IList<MNU_Category> GetAllCategories()
    {
        try
        {
            using var db = NewContext();
            return db.MNU_Categories
                .AsNoTracking()
                .OrderBy(c => c.DisplayOrder)
                .ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());   // ← always Debug.WriteLine first
            throw;                            // ← always rethrow
        }
    }

    public int CreateProduct(MNU_Product entity)
    {
        try
        {
            using var db = NewContext();
            db.MNU_Products.Add(entity);
            db.SaveChanges();
            return entity.Id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion Category
}
```

**Rules:**
- `using var db = NewContext();` — fresh context per method.
- `AsNoTracking()` on all read-only queries.
- `Debug.WriteLine(ex.ToString()); throw;` — no swallowing exceptions.
- `#region ModuleName` groups inside each manager.
- Stored procedures called via `GetListData<DTO>("EXEC ProcName")`.

### Interface Pattern
```csharp
public interface IMNUCatalog
{
    #region Category
    IList<MNU_Category> GetAllCategories();
    MNU_Category? GetCategory(int categoryId);
    int CreateCategory(MNU_Category entity);
    bool UpdateCategory(MNU_Category entity);
    #endregion Category

    #region Product
    IList<MNU_ProductListDTO> GetAllProducts();
    MNU_Product? GetProduct(int productId);
    int CreateProduct(MNU_Product entity);
    bool UpdateProduct(MNU_Product entity);
    #endregion Product
}
```

### DependencyInjection.cs
Single extension method `AddDataAccess(IServiceCollection, IConfiguration)`:
```csharp
// DbContextFactory (not AddDbContext — avoids scoped context issues in Blazor Server)
services.AddDbContextFactory<RestaurantDbConModel>(options =>
    options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));

// Scoped DbContext for Identity stores (created from factory)
services.AddScoped<RestaurantDbConModel>(sp =>
    sp.GetRequiredService<IDbContextFactory<RestaurantDbConModel>>().CreateDbContext());

// ASP.NET Identity
services.AddIdentity<ApplicationUser, IdentityRole>(options => { ... })
    .AddEntityFrameworkStores<RestaurantDbConModel>()
    .AddDefaultTokenProviders();

// Cookie config
services.ConfigureApplicationCookie(options =>
{
    options.LoginPath    = "/Security/Login";
    options.LogoutPath   = "/Security/Logout";
    options.AccessDeniedPath = "/Security/AccessDenied";
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

// Module managers — one line per module (insert-only)
services.AddScoped<IMNUCatalog, MNUCatalogManager>();
services.AddScoped<IORDOrder,   ORDOrderManager>();
// ...
```

---

## 7. Restaurant.Web Layer

### File Structure
```
Restaurant.Web/
├── App.razor                        ← Full HTML document owner
├── Routes.razor                     ← Router with AuthorizeRouteView
├── Program.cs
├── appsettings.json
├── Auth/
│   ├── AuthEndpoints.cs             ← POST /auth/login, GET /auth/logout
│   ├── DbInitializer.cs             ← EF migrate + seed roles/admin
│   ├── DocumentImageEndpoint.cs     ← GET /api/document-image/{id}
│   ├── JwtTokenService.cs
│   └── ProductImageEndpoint.cs      ← GET /api/product-image/{id}
├── Data/
│   └── DbLogger.cs                  ← Extends Common.DbLogger, writes to ADM_ErrorLogs
├── Hubs/
│   ├── ChatHub.cs                   ← SignalR for customer support chat
│   └── KitchenHub.cs                ← SignalR for kitchen board
├── Models/
│   ├── CustomerCart.cs
│   ├── InvoiceModel.cs
│   └── POSLine.cs
├── Pages/
│   ├── Navigator.cs                 ← All route constants
│   ├── SecurityPage.cs              ← Base class for all pages
│   ├── LivePageBase.cs              ← 10-second auto-refresh base
│   ├── Dashboard.razor(.cs)
│   ├── Index.razor(.cs)
│   ├── Error.cshtml(.cs)
│   ├── ADM/   ADMAuditLogList, ADMDocumentList, ADMErrorLogList, ADMUserList, ADMUserMenuAccess
│   ├── CHT/   CHTCustomerChat, CHTStaffChat
│   ├── CUS/   CUSCheckout, CUSMenu, CUSMyOrders, CUSTrackOrder
│   ├── DLV/   DLVDeliveryBoard, DLVDeliveryManEdit, DLVDeliveryManList
│   ├── MENU/  MNUAddonEdit/List, MNUCategoryEdit/List, MNUProductEdit/List,
│   │          MNUProductSizeEdit/List, MNUSetMenuEdit/List, MNUTableEdit/List
│   ├── ORD/   ORDInvoice, ORDKitchenBoard, ORDOrderDetail, ORDOrderList, ORDOrderNew
│   ├── PAY/   PAYDiscountEdit/List, PAYPaymentList
│   └── Security/ Login, Logout, Register
├── Services/
│   └── MenuAccessService.cs         ← IMenuAccessService + implementation
├── Shared/
│   ├── AuthLayout.razor             ← Login/Register layout (no sidebar)
│   ├── CustomerChatWidget.razor(.cs)← Floating chat popup for customers
│   ├── LandingLayout.razor(.cs)     ← Public storefront layout
│   ├── LoggingErrorBoundary.razor
│   ├── MainLayout.razor             ← Staff panel layout (sidebar + topbar)
│   ├── NavMenu.razor                ← Sidebar navigation
│   ├── RedirectToLogin.razor
│   ├── _DataFormTitle.razor         ← Page title component
│   ├── _EmptyGrid.razor             ← "No records found" component
│   └── _SaveCancel.razor            ← Form Save/Cancel buttons
├── Validators/
│   ├── OrderNewValidator.cs
│   └── ProductEditValidator.cs
└── wwwroot/
    ├── css/
    │   ├── site.css                 ← All custom styles
    │   └── landing.css              ← Public storefront styles
    └── images/landing/
```

---

## 8. Program.cs — Application Bootstrap

```csharp
// Serilog
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .WriteTo.Console()
    .WriteTo.File("logs/rms-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();
builder.Host.UseSerilog();

// Blazor Server
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddAntiforgery();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSignalR();

// Data + Identity (from DataAccess DI extension)
builder.Services.AddDataAccess(builder.Configuration);

// Web-layer services
builder.Services.AddScoped<IDbLogger, WebDbLogger>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<CustomerCart>();
builder.Services.AddScoped<IMenuAccessService, MenuAccessService>();
builder.Services.AddScoped<IValidator<MNU_Product>, ProductEditValidator>();
builder.Services.AddScoped<IValidator<ORD_Order>, OrderNewValidator>();

// Radzen UI services
builder.Services.AddScoped<Radzen.DialogService>();
builder.Services.AddScoped<Radzen.NotificationService>();
builder.Services.AddScoped<Radzen.TooltipService>();
builder.Services.AddScoped<Radzen.ContextMenuService>();

// Auth — one cookie scheme (IdentityConstants.ApplicationScheme)
builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = IdentityConstants.ApplicationScheme;
    options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
})
.AddJwtBearer(...);   // for future API/mobile clients

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ManagerOnly",
        policy => policy.RequireRole(AppConstants.Admin, AppConstants.Manager));
    options.AddPolicy("CashierOrAbove",
        policy => policy.RequireRole(AppConstants.Admin, AppConstants.Manager, AppConstants.Cashier));
});

// Middleware pipeline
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
```

---

## 9. Authentication & Authorization

### Why HTTP Endpoints for Login/Logout?

Blazor Server circuits have already sent the HTTP response before a page renders. ASP.NET Identity's cookie-writing requires an active `HttpResponse`. **Solution:** login/logout are real HTTP POST/GET endpoints that handle the cookie, then redirect back into Blazor.

### Auth Flow
```
User fills Login.razor form
  → HTML form POST → /auth/login (AuthEndpoints.cs)
    → SignInManager.PasswordSignInAsync()
    → Sets Identity.Application cookie
    → Redirects to /Dashboard (staff) or / (customer)

User clicks Logout
  → GET /auth/logout (AuthEndpoints.cs)
    → SignInManager.SignOutAsync()
    → Redirects to /
```

### AuthEndpoints.cs
```csharp
// POST /auth/login
endpoints.MapPost("/auth/login", async (HttpContext context,
    SignInManager<ApplicationUser> signInManager, ...) =>
{
    var form = await context.Request.ReadFormAsync();
    var email    = form["email"].ToString().Trim();
    var password = form["password"].ToString();
    // UseAntiforgery() middleware validates __RequestVerificationToken automatically

    var user = await userManager.FindByEmailAsync(email);
    var result = await signInManager.PasswordSignInAsync(user, password,
        rememberMe: form.ContainsKey("rememberMe"), lockoutOnFailure: true);

    if (result.Succeeded)
        return Results.Redirect(isStaff ? "/Dashboard" : "/");
    else
        return Results.Redirect("/Security/Login?error=invalid");
});

// GET /auth/logout
endpoints.MapGet("/auth/logout", async (HttpContext context,
    SignInManager<ApplicationUser> signInManager, ...) =>
{
    await signInManager.SignOutAsync();
    return Results.Redirect("/");
});
```

### Login.razor — Antiforgery Pattern
Login page uses a plain HTML `<form method="post">` (not Blazor EditForm) with an antiforgery token created during prerender:
```csharp
// Login.razor.cs OnInitialized():
RequestToken = antiforgery.GetAndStoreTokens(httpContext.HttpContext!).RequestToken ?? string.Empty;
```
```html
<form method="post" action="/auth/login">
    <input type="hidden" name="__RequestVerificationToken" value="@RequestToken" />
    <input type="hidden" name="returnUrl" value="@ReturnUrl" />
    <input name="email" type="email" />
    <input name="password" type="password" />
    <button type="submit">Sign in</button>
</form>
```

### Roles
| Role | Access |
|---|---|
| `Admin` | Everything |
| `Manager` | Most management + user creation (not Admin role) |
| `Cashier` | POS, orders, payments, discount max 10% |
| `Customer` | Online menu, cart, checkout, orders, tracking, chat |
| `DeliveryMan` | Delivery board, location update |

### SecurityPage.cs — All pages inherit this
```csharp
public abstract class SecurityPage : ComponentBase
{
    [Inject] protected AuthenticationStateProvider AuthenticationState { get; set; } = default!;
    [Inject] protected NavigationManager Navigation { get; set; } = default!;
    [Inject] protected IJSRuntime JS { get; set; } = default!;

    protected string CurrentUrl  => Navigation.Uri;
    protected string CurrentPath => "/" + Navigation.ToBaseRelativePath(Navigation.Uri)
                                             .Split('?','#')[0].Trim('/');

    protected async Task<string> CurrentUserNameAsync() { ... }
    protected async Task<bool>   IsInRoleAsync(string role) { ... }
    protected async Task<string> CurrentUserIdAsync() { ... }
}
```

### Routes.razor
```razor
<Router AppAssembly="typeof(App).Assembly">
    <Found Context="routeData">
        <AuthorizeRouteView RouteData="routeData" DefaultLayout="typeof(MainLayout)">
            <NotAuthorized>
                <RedirectToLogin />
            </NotAuthorized>
        </AuthorizeRouteView>
    </Found>
</Router>
```

### App.razor
Owns the full HTML document — `<head>`, CSS links, `<HeadOutlet>`, `blazor.server.js`. All routes share the same CSS because App.razor is loaded on every page.

---

## 10. Page Architecture

### Three Layouts

| Layout | Used by | Has sidebar? |
|---|---|---|
| `MainLayout` | All staff pages (Dashboard, MENU, ORD, PAY, etc.) | ✅ Yes |
| `LandingLayout` | Customer-facing pages (CUS/*, Index) + public | ❌ No (top nav) |
| `AuthLayout` | Login, Register | ❌ No (blank) |

### Page File Convention

Every page is **two files**:
```
Pages/MENU/MNUProductList.razor       ← Markup only
Pages/MENU/MNUProductList.razor.cs    ← Code-behind (partial class)
```

### .razor file
```razor
@page "/MENU/ProductList"
@attribute [Authorize]              ← or [Authorize(Roles = "Admin,Manager")]
@inherits SecurityPage              ← always inherit SecurityPage
@using Radzen.Blazor               ← add usings as needed

<_DataFormTitle Title="Product List" />

<a class="btn btn-blueTwo btn-sm mb-3" href="@Navigator.ProductEdit">New Product</a>

<RadzenDataGrid Data="@ProductList" TItem="MNU_ProductListDTO"
                AllowFiltering="true" AllowSorting="true" AllowPaging="true"
                PageSize="20" FilterMode="FilterMode.SimpleWithMenu"
                PagerHorizontalAlign="HorizontalAlign.Left"
                ShowPagingSummary="true" class="rz-shadow-2">
    <Columns>
        <RadzenDataGridColumn TItem="MNU_ProductListDTO"
                              Property="Name" Title="Name" />
        <RadzenDataGridColumn TItem="MNU_ProductListDTO"
                              Title="Actions" Filterable="false" Sortable="false">
            <Template Context="row">
                <a class="btn btn-sm btn-edit" href="@($"{Navigator.ProductEdit}?id={row.Id}")">Edit</a>
            </Template>
        </RadzenDataGridColumn>
    </Columns>
</RadzenDataGrid>
```

### .razor.cs file (code-behind)
```csharp
namespace Restaurant.Web.Pages.MENU;

// PRIMARY CONSTRUCTOR — inject via constructor, store as m_ fields
public partial class MNUProductList(
    IMNUCatalog catalog,
    IDbLogger logger) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;

    // Public properties for data binding
    public IList<MNU_ProductListDTO> ProductList { get; set; } = new List<MNU_ProductListDTO>();

    protected override async Task OnInitializedAsync()
    {
        try
        {
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;    // ← always rethrow — LoggingErrorBoundary catches it for the UI
        }
    }

    private async Task LoadAsync()
    {
        // Task.Run() offloads blocking DB work from the Blazor circuit thread
        ProductList = await Task.Run(() => m_Catalog.GetAllProducts());
    }
}
```

**Rules:**
- Always `private readonly` fields named with `m_` prefix.
- Always `try/catch → m_Log.CriticalEntry → throw` in `OnInitializedAsync`.
- Use `Task.Run()` for every DB call to avoid blocking the Blazor circuit.
- Public properties for two-way binding.
- Never call DB directly from `.razor` markup — always via page code-behind.

### Edit Page Pattern
```csharp
public partial class MNUProductEdit(
    IMNUCatalog catalog,
    IDbLogger logger,
    NavigationManager navigation) : SecurityPage
{
    [SupplyParameterFromQuery(Name = "id")]   // ?id=5 from URL
    public int Id { get; set; }

    public MNU_Product Model { get; set; } = new();
    public bool IsEdit => Id > 0;
    public bool IsSaving { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        if (IsEdit)
        {
            var existing = await Task.Run(() => m_Catalog.GetProduct(Id));
            if (existing is not null) Model = existing;
        }
        else
        {
            Model = new MNU_Product
            {
                IsActive   = true,
                RecordedBy = await CurrentUserNameAsync(),
                RecordedOn = DateTime.Now
            };
        }
    }

    private async Task SaveAsync()
    {
        try
        {
            IsSaving = true;
            ErrorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(Model.Name) || Model.CategoryId <= 0)
            {
                ErrorMessage = "Name and category are required.";
                return;
            }

            Model.RecordedBy = await CurrentUserNameAsync();

            if (IsEdit) await Task.Run(() => m_Catalog.UpdateProduct(Model));
            else        await Task.Run(() => m_Catalog.CreateProduct(Model));

            navigation.NavigateTo(Navigator.ProductList);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not save. Please try again.";
        }
        finally
        {
            IsSaving = false;
        }
    }
}
```

---

## 11. Navigator.cs — Route Constants

**Never hardcode URLs in markup.** Always use `Navigator.*`:
```csharp
public static class Navigator
{
    public const string Home      = "/";
    public const string Dashboard = "/Dashboard";
    public const string Login     = "/Security/Login";
    public const string Logout    = "/auth/logout";

    #region MENU
    public const string CategoryList   = "/MENU/CategoryList";
    public const string CategoryEdit   = "/MENU/CategoryEdit";
    public const string ProductList    = "/MENU/ProductList";
    public const string ProductEdit    = "/MENU/ProductEdit";
    // ...
    #endregion MENU

    #region ADM
    public const string AuditLogList = "/ADM/AuditLogList";
    public const string DocumentList = "/ADM/DocumentList";
    #endregion ADM

    #region CHT
    public const string CustomerChat = "/CHT/Chat";
    public const string StaffChat    = "/CHT/StaffChat";
    #endregion CHT
}
```

---

## 12. Shared Components

### `_DataFormTitle.razor`
Page title with optional subtitle and action slot:
```razor
<_DataFormTitle Title="Product List" />
<_DataFormTitle Title="Edit Product" Subtitle="Update product details">
    <Actions><button>Extra button</button></Actions>
</_DataFormTitle>
```

### `_SaveCancel.razor`
Standard form footer:
```razor
<_SaveCancel CancelUrl="@Navigator.ProductList" IsSaving="@IsSaving" />
```

### `_EmptyGrid.razor`
"No records were found." message shown when grid has no data.

### `LoggingErrorBoundary.razor`
Wraps `@Body` in `MainLayout`. Catches unhandled exceptions → logs them via `IDbLogger` → shows a user-friendly error UI with "Try again" button. Never shows raw stack traces.

### `RedirectToLogin.razor`
Used in `Routes.razor` as `<NotAuthorized>` fallback — redirects to `/Security/Login`.

---

## 13. Layouts

### MainLayout.razor (Staff Panel)
- Sticky topbar: logo ("ARVEX" gradient box), storefront link, user display, logout
- Left sidebar (280px): `<NavMenu />` component
- Main content: rounded white card wrapping `@Body`
- Access check: on every route change, calls `IMenuAccessService.IsAllowedAsync()`. Redirects to AccessDenied if not allowed.

### NavMenu.razor
- Reads `AppMenus.All` filtered by `IMenuAccessService.GetVisibleMenusAsync()`
- Groups menus by their `Group` key (MENU, ORDERS, ONLINE, FINANCE, ADMIN)
- Active route highlighted: `bg-indigo-600 text-white`
- Inactive: `text-slate-600 hover:bg-slate-100`
- Icon per menu key via `MenuIcon(key)` switch expression (emoji icons)
- Reloads on `Navigation.LocationChanged`

### LandingLayout.razor (Public Storefront)
- Full public website layout for customer-facing pages
- Top navigation bar with brand, menu links, cart chip, sign in/out
- Side drawer (☰ button) for authenticated customers: My Orders, Track Order, Support Chat
- Mobile hamburger menu
- Footer with links, social icons, QR code
- `CustomerChatWidget` embedded at bottom for chat popup

### AuthLayout.razor (Login/Register)
```razor
@inherits LayoutComponentBase
<RadzenComponents @rendermode="InteractiveServer" />
@Body
```
No chrome — just the form centered on the page.

---

## 14. MenuAccessService.cs — Per-User Menu Permissions

```csharp
public interface IMenuAccessService
{
    Task<IReadOnlyList<MenuDefinition>> GetVisibleMenusAsync();
    Task<bool> IsAllowedAsync(string menuKey);
    Task<Dictionary<string, bool>> GetEffectiveAsync(string userId, IReadOnlyList<string> roles);
    Task SaveAsync(string userId, IReadOnlyDictionary<string, bool> permissions, string recordedBy);
    Task ResetAsync(string userId, string recordedBy);
}
```

**Priority:** DB override (`ADM_UserMenuPermissions`) wins over `DefaultRoles` from `AppMenus.All`.

Admins and Managers always have `UserMenuAccess = true` (enforced in code, not just DefaultRoles).

---

## 15. DbInitializer.cs — Startup Seed

Runs on every app start:
1. `db.Database.MigrateAsync()` — applies pending EF migrations.
2. If schema already exists but migrations are missing from `__EFMigrationsHistory`, baselines them (safe upgrade path).
3. Seeds all roles from `AppConstants.Roles`.
4. Seeds admin user: email from `SeedAdmin:Email` env var (default `admin@rms.local`), password from `SeedAdmin:Password` (default `Admin@123`).
5. Seeds one sample `MNU_Category` + `MNU_Product` if the catalog is empty.

---

## 16. Database

### Connection String (appsettings.json)
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.\\SQLEXPRESS;Database=RestaurantManagement;Trusted_Connection=True;TrustServerCertificate=True"
  }
}
```
Override per machine via environment variable: `ConnectionStrings__DefaultConnection`.

### Migrations
Stored in `Restaurant.DataAccess/Migrations/`. Apply with:
```powershell
dotnet ef database update --project Restaurant.DataAccess --startup-project Restaurant.Web
# Or in VS PMC with Default project = Restaurant.DataAccess:
Update-Database
```
Add a new migration:
```powershell
dotnet ef migrations add MyMigrationName --project Restaurant.DataAccess --startup-project Restaurant.Web
```

### Stored Procedures
`Restaurant.DataAccess/Misc/StoredProcedures.sql` — run manually in SSMS after migration.
Used for: `GetAllProducts`, `GetAllSetMenus`, `GetAllPayments`, `GetAllDiscounts`, `GetAllDeliveryMen`, `GetNextOrderNumber`, `GetCustomerProfile`, `GetMyOrders`, `GetAssignedDeliveryMan`.

---

## 17. SignalR Hubs

### KitchenHub (`/kitchenHub`)
```csharp
public class KitchenHub : Hub
{
    public async Task SendNewOrder(string orderNumber, string message)
        => await Clients.All.SendAsync("NewOrderAlert", orderNumber, message);
}
```
Used by: `ORDOrderNew` (places order) → `ORDKitchenBoard` (receives alert).

### ChatHub (`/chatHub`)
Groups: `"staff"` (all staff), `"customer_{userId}"` (one customer's circuit).

```csharp
public async Task JoinStaff()   => await Groups.AddToGroupAsync(Context.ConnectionId, "staff");
public async Task JoinCustomer(string customerId)
    => await Groups.AddToGroupAsync(Context.ConnectionId, $"customer_{customerId}");

// Customer sends → staff group receives "ReceiveCustomerMessage"
// Staff replies  → customer group receives "ReceiveStaffReply"
//               → staff group also receives "StaffReplySent" (so other tabs update)
```

---

## 18. Image Storage Pattern

Product images and landing page document images are stored as `byte[]` in the database. A minimal API endpoint serves them:

```csharp
// GET /api/product-image/{id}
endpoints.MapGet("/api/product-image/{id:int}", async (int id, IDbContextFactory<...> factory) =>
{
    await using var db = await factory.CreateDbContextAsync();
    var row = await db.MNU_Products
        .AsNoTracking()
        .Where(p => p.Id == id && p.ImageData != null)
        .Select(p => new { p.ImageData, p.ImageContentType })
        .FirstOrDefaultAsync();

    if (row?.ImageData is null) return Results.NotFound();
    return Results.File(row.ImageData, row.ImageContentType ?? "image/jpeg");
});
```

In pages, image URLs are:
```csharp
// DB image exists → serve from endpoint
string url = product.HasImage ? $"/api/product-image/{product.Id}" : fallbackUrl;
```

---

## 19. CSS & UI Style

### CSS Variables (site.css)
```css
:root {
    --navy-900: #0f172a;
    --navy-800: #1e293b;
    --navy-700: #334155;
    --gold-500: #d4a853;
    --gold-600: #c9973a;
    /* ... */
}
```

### Button Classes
| Class | Color | Use |
|---|---|---|
| `btn-blueTwo` | Indigo `#4f46e5` | Primary action (New, Save) |
| `btn-grayOne` | White/gray border | Secondary actions (Deactivate, Toggle) |
| `btn-edit` | Sky blue `#0284c7` | Edit links in grids |
| `btn-redOne` | Red `#dc2626` | Danger actions |
| `btn-brownTwo` | Dark navy `#0f172a` | Dark accent button |

### Radzen DataGrid Standard Config
Every list page uses the same Radzen grid setup:
```razor
<RadzenDataGrid Data="@List" TItem="YourDTO"
                AllowFiltering="true"
                AllowSorting="true"
                AllowPaging="true"
                PageSize="20"
                FilterMode="FilterMode.SimpleWithMenu"
                PagerHorizontalAlign="HorizontalAlign.Left"
                ShowPagingSummary="true"
                class="rz-shadow-2">
```

### Status Badges
```html
<span class="badge bg-success">Active</span>
<span class="badge bg-secondary">Inactive</span>
<span class="badge bg-danger">Locked</span>
<span class="badge bg-info text-dark">Pending</span>
```

### Dashboard Stat Card
```html
<a class="stat-card" href="@Navigator.ProductList">
    <span class="stat-icon">◈</span>
    <span class="stat-label">Active products</span>
    <strong>@ActiveProducts</strong>
    <span class="stat-link">Manage products →</span>
</a>
```

### Page Title
```razor
<_DataFormTitle Title="Product List" />
```

### Form Layout (Edit pages)
```razor
<EditForm Model="@Model" OnValidSubmit="SaveAsync">
    <div class="row mb-2">
        <label class="col-sm-2 col-form-label">Name</label>
        <div class="col-sm-6">
            <InputText class="form-control" @bind-Value="Model.Name" />
        </div>
    </div>
    @if (!string.IsNullOrWhiteSpace(ErrorMessage))
    {
        <div class="alert alert-danger">@ErrorMessage</div>
    }
    <_SaveCancel CancelUrl="@Navigator.ProductList" IsSaving="@IsSaving" />
</EditForm>
```

### Tailwind Utility Classes
Bootstrap AND Tailwind-compatible utilities are used in the same project. The `site.css` includes both Bootstrap grid classes and Tailwind-like flex/spacing utilities (flex, items-center, gap-*, etc.).

---

## 20. FluentValidation

```csharp
// Validator
public class ProductEditValidator : AbstractValidator<MNU_Product>
{
    public ProductEditValidator()
    {
        RuleFor(p => p.Name).NotEmpty().MaximumLength(120);
        RuleFor(p => p.Price).GreaterThanOrEqualTo(0);
        RuleFor(p => p.CategoryId).GreaterThan(0);
    }
}

// Register in Program.cs
builder.Services.AddScoped<IValidator<MNU_Product>, ProductEditValidator>();
```

---

## 21. LivePageBase.cs — Auto-refresh Pages

Kitchen board and tracking pages inherit `LivePageBase` for a 10-second server-side refresh:
```csharp
public abstract class LivePageBase : SecurityPage, IAsyncDisposable
{
    protected abstract Task RefreshAsync();

    // Starts a PeriodicTimer on first render, calls RefreshAsync() every 10 seconds
    // Uses SemaphoreSlim(1,1) to prevent concurrent refreshes
    // CancellationTokenSource stops the timer on dispose
}
```

Usage:
```csharp
public partial class ORDKitchenBoard : LivePageBase
{
    protected override async Task RefreshAsync()
    {
        Orders = await Task.Run(() => m_Orders.GetAllOrders("active"));
        // StateHasChanged() is called by the base timer loop
    }
}
```

---

## 22. Customer Chat Widget

**Floating popup** embedded in `LandingLayout.razor` for authenticated customers:

```razor
<CustomerChatWidget @rendermode="InteractiveServer" />
```

**Must use `@rendermode="InteractiveServer"`** because `LandingLayout` is static SSR — without this, the interactive button click would not work.

The widget:
- Shows a 💬 FAB button (fixed bottom-right)
- Opens a chat panel popup on click
- Connects to `ChatHub` via `HubConnection`
- Lazy-loads conversation from DB on first open
- Real-time incoming messages via SignalR `ReceiveStaffReply`
- Read-tick updates via `MessagesRead` event
- Unread count badge on the FAB

---

## 23. Project Domain Modules Summary

| Prefix | Module | Key entities | Interface |
|---|---|---|---|
| `MNU_` | Menu & Catalog | Category, Product, ProductSize, Addon, SetMenu, SetMenuItem | `IMNUCatalog` |
| `ORD_` | Orders | Table, Order, OrderItem, OrderStatusHistory | `IORDOrder` |
| `PAY_` | Payments | Payment, Discount | `IPAYFinance` |
| `DLV_` | Delivery | DeliveryMan | `IDLVDelivery` |
| `CUS_` | Customer | CustomerProfile | `ICUSCustomer` |
| `ADM_` | Administration | AuditLog, ErrorLog, UserMenuPermission, ProjectDocument | `IADMAudit`, `IADMErrorLog`, `IADMUserMenu`, `IADMProjectDocument` |
| `CHT_` | Chat | Conversation, Message | `ICHTChat` |

---

## 24. Key Design Decisions

| Decision | Reason |
|---|---|
| `IDbContextFactory` over `AddDbContext` | Blazor Server circuits are long-lived; a single shared `DbContext` causes "second operation" exceptions with concurrent calls |
| HTTP endpoints for login/logout | Blazor Server cannot write cookies from a running circuit — cookies need an active `HttpResponse` |
| One `IdentityConstants.ApplicationScheme` cookie | A second `"Cookies"` scheme silently discards the identity cookie after page reload |
| `Task.Run()` for every DB call | Keeps the Blazor circuit thread free; prevents UI freezing on slow queries |
| Soft delete (`IsActive`) everywhere | No important business records are hard-deleted; audit history preserved |
| `m_` prefix for private fields | Project convention for all code-behind files |
| `Debug.WriteLine(ex); throw;` in managers | Preserves full stack trace for debugging; never swallows exceptions |
| Stored procedures for heavy list queries | Faster than EF LINQ for complex joins (product list, payment list, etc.) |
| Images as `byte[]` in DB | Simplifies deployment — no file system management or cloud storage needed |
| `@rendermode="InteractiveServer"` only where needed | Reduces circuit overhead; most pages are SSR-compatible |

---

## 25. Build & Run

```powershell
# Restore and build
dotnet build Restaurant.slnx

# Run
dotnet run --project Restaurant.Web

# Apply migrations
dotnet ef database update --project Restaurant.DataAccess --startup-project Restaurant.Web

# Run tests
dotnet test Restaurant.slnx
```

**Default credentials:**
- URL: `https://localhost:7xxx` (see `Properties/launchSettings.json`)
- Admin: `admin@rms.local` / `Admin@123`
- Customer self-registration: `/Security/Register`

---

## 26. Adding a New Module — Checklist

When adding a new module (e.g. `RPT_` for reports):

1. **Domain** — create `Restaurant.Domain/RPT/RPT_*.cs` with entities + DTOs implementing `IRecordedEntity`
2. **Global.cs** — add any new enums
3. **DbContext** — add `DbSet<RPT_*>` + FK in `OnModelCreating`
4. **Interface** — create `Restaurant.DataAccess/Ifaces/RPT/IRPTReport.cs`
5. **Manager** — create `Restaurant.DataAccess/Managers/RPT/RPTReportManager.cs` inheriting `BaseDataManager`
6. **DI** — add `services.AddScoped<IRPTReport, RPTReportManager>();`
7. **Migration** — `dotnet ef migrations add AddReportTables ...`
8. **Navigator** — add route constants in `Navigator.cs`
9. **AppMenus** — add `MenuDefinition` entries in `AppMenus.All`
10. **NavMenu icon** — add case in `MenuIcon()` switch
11. **Pages** — create `Pages/RPT/RPTXxxList.razor` + `.razor.cs` and `RPTXxxEdit.razor` + `.razor.cs`

---

## 27. Test Project

`Restaurant.Tests/` uses **xUnit + Moq + FluentAssertions**.

```
Restaurant.Tests/
├── CartTests.cs
├── InvoiceTests.cs
└── ValidatorTests.cs
```

Run: `dotnet test Restaurant.slnx`
Expected: 13/13 passing.

---

*This document describes the system as built. Update it whenever a new module, convention, or architectural decision is added.*
