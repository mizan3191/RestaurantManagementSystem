# Restaurant Management System — Blazor Server (.NET 10)

Clean layering + naming from `PROJECT.md`, domain/features from the restaurant brief, **implemented as Blazor Server components (no Razor Pages)**.

## Solution layout

```
RestaurantSystem/
├── Restaurant.slnx
├── Restaurant.Common/        ← IDbLogger, DbLogger, TimeZoneUtility, AppConstants
├── Restaurant.Domain/        ← Entities + DTOs, grouped by module (MENU, ORD, PAY, DLV, CUS, ADM)
├── Restaurant.DataAccess/    ← DbContext, BaseDataManager, Ifaces/Managers, DI, Migrations, Misc SPs
├── Restaurant.Web/           ← Blazor Server UI, Security, Shared components, Hubs, Validators
└── Restaurant.Tests/         ← xUnit + Moq + FluentAssertions
```

### Module prefixes (PROJECT.md convention)

| Prefix | Area | Example |
|---|---|---|
| `MNU_` | Categories, products, sizes, addons, set menus, tables | `MNU_Product`, `MNUProductList` |
| `ORD_` | Orders, order items, status history, kitchen board | `ORD_Order`, `ORDKitchenBoard` |
| `PAY_` | Payments and discounts | `PAY_Payment`, `PAYDiscountList` |
| `DLV_` | Delivery men, delivery board, live location | `DLV_DeliveryMan`, `DLVDeliveryLocation` |
| `CUS_` | Customer profile, online menu/cart/checkout/tracking | `CUS_CustomerProfile`, `CUSCheckout` |
| `ADM_` | Audit log | `ADM_AuditLog`, `ADMAuditLogList` |

Every entity uses `int Id`, `IsActive` (soft delete), `RecordedBy`, `RecordedOn`. Page models inherit `SecurityPage` (kitchen/tracking inherit `LivePageBase` → `SecurityPage`), use `[Authorize]`, primary constructors, `m_` fields, and `try/catch → m_Log.CriticalEntry → throw`. Managers inherit `BaseDataManager`, use `Debug.WriteLine(ex.ToString()); throw;`, and `#region` blocks.

## Run it

1. Update `Restaurant.Web/appsettings.json` → `ConnectionStrings:DefaultConnection` (default: local SQL Server Express `RestaurantManagement`). Keep it out of source control and override it per machine with `ConnectionStrings__DefaultConnection` if needed.
2. Apply the EF migrations (creates Identity + domain tables, including `CUS_CustomerProfiles`). **Visual Studio Package Manager Console is supported** — `Microsoft.EntityFrameworkCore.Tools` is installed in `Restaurant.Web`, so `Add-Migration` and `Update-Database` are available.

   In PMC, set **Default project** to `Restaurant.DataAccess` and set `Restaurant.Web` as the **StartUp Project** in Solution Explorer, then run:
   ```powershell
   Add-Migration MyNewMigration
   Update-Database
   ```
   Or pass the projects explicitly (works regardless of the dropdowns):
   ```powershell
   Add-Migration MyNewMigration -Project Restaurant.DataAccess -StartupProject Restaurant.Web
   Update-Database -Project Restaurant.DataAccess -StartupProject Restaurant.Web
   ```
   CLI equivalent, if you prefer it:
   ```powershell
   dotnet ef database update --project Restaurant.DataAccess --startup-project Restaurant.Web
   ```
   If the CLI warns that the EF tools version is older than the runtime, update it once:
   ```powershell
   dotnet tool update --global dotnet-ef --version 10.0.14
   ```
   On first run `DbInitializer` also creates the DB if no migration has been applied, seeds roles, admin and a sample product.
3. Run the stored procedures script manually in SQL Server (SSMS / sqlcmd):
   ```
   Restaurant.DataAccess/Misc/StoredProcedures.sql
   ```
   The managers call `GetAllProducts`, `GetAllSetMenus`, `GetAllPayments`, `GetAllDiscounts`, `GetAllDeliveryMen`, `GetNextOrderNumber`, plus the new customer procedures `GetCustomerProfile`, `GetMyOrders`, `GetAssignedDeliveryMan`.
4. Start the app:
   ```powershell
   dotnet run --project Restaurant.Web
   ```
5. Sign in with `admin@rms.local` / `Admin@123`, or register a customer account at `/Security/Register`. The seed admin is configurable: set `SeedAdmin__Email` and `SeedAdmin__Password` environment variables (never commit the password). Passwords are never stored in plain text — ASP.NET Identity writes a salted PBKDF2 hash to `AspNetUsers.PasswordHash`. If the database already has all tables but its `__EFMigrationsHistory` is from an older migration set, `DbInitializer` records the current migrations as applied instead of recreating the tables. Replace the placeholder `Jwt:Key` before using any API/mobile client.

## Build / test

```powershell
dotnet build Restaurant.slnx
dotnet test Restaurant.slnx
```

Verified: 0 build errors, 0 warnings, 13/13 tests passing.

## Host & rendering

`App.razor` owns the full document (`<head>` + CSS links + `<HeadOutlet>` + `blazor.server.js`), so styles load on **every** route — not only `/`. Routing lives in `Routes.razor`, rendered with `@rendermode="InteractiveServer"`; that is what makes `EditForm`, buttons and the timer pages truly interactive. `Program.cs` calls `MapStaticAssets()` for the scoped CSS bundle and `_framework/blazor.server.js`, plus `UseStaticWebAssets()` so this also works when launched outside the Development environment. `_Host.cshtml` is no longer used and has been removed. `Error.razor` handles `/Error` for the exception handler.

## Premium design

Arvex-branded design system in `wwwroot/css/site.css`: midnight-navy + warm-gold palette, serif display headings, gradient topbar with monogram and "Restaurant Management" sub-brand, hoverable sidebar, metric tiles and a hero on the dashboard, elevated auth cards on Login/Register, refined tables/buttons/forms, and a textured "paper" invoice with a gold inner border. Print styles keep only the invoice sheet (A4, 12 mm, colours preserved). Palette and fonts are CSS variables at the top of `site.css`.

## Implemented features

- **Counter (POS):** Dine-In / Parcel / Delivery orders with table or customer validation, size-based pricing, role-checked discounts, 5% tax, status history and delivery-man assignment.
- **Kitchen display:** `/ORD/KitchenBoard` shows live KOT tickets, auto-refreshes every 10 seconds, and advances Pending → Confirmed → Preparing → Ready. New orders are broadcast over SignalR `KitchenHub` when placed (POS or online).
- **Online customer flow:** self-registration as `Customer`, browsable menu with size selection and combos, per-circuit scoped cart, checkout with saved delivery address, order history, self-cancel (before handover), and a tracking page that auto-refreshes and shows the assigned rider's live coordinates on OpenStreetMap.
- **Delivery app:** manager-managed rider list, availability toggle, assigned-orders board, `/DLV/MyLocation` for lat/lng updates and "Mark Delivered".
- **Set menus (combos), product sizes, addons, dine-in tables.**
- **Role restrictions:** Admin, Manager, Cashier, Customer, DeliveryMan (Identity + policies). Cashier discount capped at 10%, Manager/Admin unlimited, discounts can be role-scoped.
- **Payments:** cash/card/online/split with partial/full status updates and audit entries.
- **Print invoice:** `/ORD/Invoice?id=<orderId>` — compact print-ready slip with centered company name/address header, order information (invoice no, date, type, status, table/customer, served by), item lines, subtotal/discount/tax/grand total, payment breakdown with paid/due/change, and a footer message. `Print Invoice` links exist on the order list, order detail and customer tracking pages; print hides the sidebar/topbar via `@media print`. Company details and the footer message live in `AppConstants` (`CompanyName`, `CompanyTagline`, `CompanyAddress`, `CompanyPhone`, `InvoiceFooterMessage`) — currently branded as **Arvex, Netrakona**; the phone line is hidden while `CompanyPhone` is empty.
- **Cross-cutting:** ASP.NET Identity + cookie auth for Blazor. Login/logout go through the real HTTP endpoints `/auth/login` and `/auth/logout` (Identity cookies cannot be written from a running Blazor Server circuit); the login form carries an antiforgery token. Passwords are stored only as salted Identity hashes in `AspNetUsers.PasswordHash`. JWT + refresh-token service is available for future API/mobile clients; Serilog (console + rolling file) plus the `IDbLogger` page pattern; FluentValidation validators; AutoMapper profile; plain Bootstrap tables/grids (no third-party UI license needed); sidebar/topbar layout and shared title/save/cancel/empty-grid components; `Navigator` route constants.

## Notes / deliberate choices

- **Blazor Server instead of Razor Pages**, as requested. `.razor` components replace `.cshtml`, but the folder/naming/DI patterns from `PROJECT.md` are kept. `_Host.cshtml` is gone; the leftover framework `Error.cshtml(.cs)` files are not mapped (the routed error page is `Error.razor`).
- The manager/data-access pattern from `PROJECT.md` is used instead of MediatR/CQRS command handlers; `IMNUCatalog`/`IORDOrder`/`ICUSCustomer` etc. are the application boundary. CQRS can be layered on later without changing the UI.
- Kitchen/tracking "live" updates use a 10-second server-side refresh; the SignalR hub is available for external clients that want push notifications.
- Redis menu caching, Stripe/SSLCommerz sandbox and `.trdp` report designer files are not included (optional items in the brief).
- `GetNextOrderNumber` generates a daily sequence; for multi-instance production use, replace it with a locked `AutoGen` table as described in `PROJECT.md` §21.7.
