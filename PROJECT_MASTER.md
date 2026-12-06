# Arvex RMS — Master Project Context

> **Purpose of this file:** it is the single document an AI (or a new developer) can read to understand this
> project *completely* — business logic, domain relations, access rules, every route, every UI pattern
> (staff back-office **and** the customer-facing e-commerce storefront), and the traps.
>
> **Last verified against source:** 2026-12-06. Every rule below was read out of the actual code, not assumed.
> If code and this document ever disagree, **the code wins** — then update this file.

---

## 0. How to read this document

| If you need to… | Read |
|---|---|
| Understand what the product does and who uses it | §1, §8 |
| Know every table, field and foreign key | §4 |
| Change order/pricing/status behaviour | §7.2 – §7.5 |
| Know who can open which page | §8, §9 |
| Build or restyle a screen | §10, §11, §12 |
| Understand the customer storefront (menu → cart → checkout → tracking) | §11 |
| Add a new module | §17.3 |
| Avoid breaking something subtle | §18 |

**Truth hierarchy:** source code → this file → `PROJECT.md` (the older architecture note, now partially
out of date — it predates the `ACC_` finance module, `DLV_Dispatch`, `ORD_Fulfillment`,
`MNU_Availability`, the counter/POS order board and the pickup-hold logic).

---

## 1. What this product is

A **single-tenant restaurant management system** for a Mexican / taco / fast-food brand
(**"Arvex" — Restaurant & Takeaway**, Netrakona, Bangladesh). It is one ASP.NET Core Blazor Server app
that serves three completely different surfaces from the same process:

1. **Staff back-office** (`/Dashboard` and everything under `MainLayout`) — catalog, POS, kitchen, dispatch,
   payments, discounts, money/profit accounting, users, audit logs, landing-page media.
2. **Public marketing site + online store** (`/` and everything under `LandingLayout`) — a Talkin'-Tacos-style
   landing page plus a full customer e-commerce flow: browse menu → cart → checkout (delivery or self-pickup)
   → live order tracking → support chat.
3. **Auth surface** (`AuthLayout`) — login / register / printable invoice.

### The business in one paragraph

A customer either walks in (dine-in at a table), orders at the counter for takeaway (POS, "parcel"),
or orders online. Online ordering has exactly **two** fulfilment modes:

- **Home delivery** — pay online or cash on delivery; a rider is dispatched from the Delivery Board.
- **Self pickup** — **must be paid online in advance** (cash on pickup is explicitly refused); the customer
  books a pickup slot at least 30 minutes out, gets a 6-character pickup code, and the restaurant holds the
  ready order for 8 hours before it may be released.

The kitchen works from a live Kitchen Board that advances tickets `Pending → Confirmed → Preparing → Ready`.
Money is tracked twice on purpose: **operational** (`PAY_Payments`, per order) and **managerial**
(`ACC_Expenses` + cash-drawer settings, producing sales / expenses / profit / margin).

### Company constants (invoice + branding)

```csharp
CompanyName         = "Arvex"
CompanyTagline      = "Restaurant & Takeaway"
CompanyAddress      = "Netrakona, Bangladesh"
CompanyPhone        = ""            // intentionally blank
InvoiceFooterMessage= "Thank you for choosing Arvex — good food, good moments. We look forward to serving you again!"
DefaultCashierDiscountPercent = 10m // hard ceiling for the Cashier role
```

---

## 2. Tech stack & runtime

| Area | Choice |
|---|---|
| Runtime | **.NET 10** (`net10.0`), nullable enabled, implicit usings |
| UI | **Blazor Server** (interactive server render mode) — no WebAssembly |
| Data | **EF Core 10** + **SQL Server** (`Microsoft.EntityFrameworkCore.SqlServer`) |
| Identity | ASP.NET Core Identity (`IdentityDbContext<ApplicationUser>`), cookie auth |
| Component library | **Radzen.Blazor 13.4.1** (DataGrid, Dialog, Notification, Tooltip, ContextMenu) |
| CSS | **Bootstrap 5** + a large hand-written `site.css`, plus a **separate scoped design system** `landing.css`; Tailwind-like utility class names are used inline in markup (they are implemented in the project CSS, no Tailwind build step) |
| Realtime | **SignalR** — `KitchenHub` (`/kitchenHub`), `ChatHub` (`/chatHub`) |
| Logging | **Serilog** (console + rolling file `logs/rms-yyyyMMdd.log`) + a DB error log |
| Validation | **FluentValidation** (registered + unit-tested; see §18 for how it is *not* wired into `EditForm`) |
| Mapping | **AutoMapper** (`MappingProfile` in DataAccess) |
| Tests | **xUnit + Moq + FluentAssertions** |
| Solution file | `Restaurant.slnx` (new XML solution format, not `.sln`) |

**Dev URLs** (`Properties/launchSettings.json`): `https://localhost:7202`, `http://localhost:5069`,
IIS Express `http://localhost:57392` / `https://localhost:44353`.

**Seeded login:** `admin@rms.local` / `Admin@123` (override with `SeedAdmin__Email` / `SeedAdmin__Password`).

---

## 3. Solution layout & layering rules

```
RestaurantSystem/
├── Restaurant.slnx
├── Restaurant.Common/          → constants, menu definitions, logger abstraction, time utils
├── Restaurant.Domain/          → entities + DTOs + pure rule classes. NO EF, NO logic, NO DI
├── Restaurant.DataAccess/      → DbContext, Identity user, interfaces, managers, DI, migrations, SQL
├── Restaurant.Web/             → Blazor pages, layouts, hubs, endpoints, validators, models, wwwroot
├── Restaurant.Tests/           → xUnit
└── docs/UserManual/            → sample SQL + manual styling
```

Dependency direction (strict, one way):

```
Web ──▶ DataAccess ──▶ Domain
 └────────────────────▶ Common        (Domain and Common reference nothing)
```

**Hard rules**

- Domain never references EF Core. Display-only fields use `[NotMapped]`.
- Web never touches `DbContext` directly for business reads/writes — it goes through a manager interface
  (`IMNUCatalog`, `IORDOrder`, …). The two exceptions are deliberate: `MenuAccessService` and
  `ADMUserList` use `IDbContextFactory` directly for identity/menu-permission queries.
- All money and quantity fields are `decimal`. Every decimal column is forced to `decimal(18,2)` by a
  loop in `OnModelCreating` — do not add per-property precision.

---

## 4. Domain model

### 4.1 Universal conventions

Every persisted entity implements `IRecordedEntity`:

```csharp
public interface IRecordedEntity
{
    int Id { get; set; }
    string? RecordedBy { get; set; }   // username of the actor
    DateTime RecordedOn { get; set; }  // local server time (DateTime.Now, not UTC)
    bool IsActive { get; set; }        // soft-delete flag
}
```

**Entity name prefix = module.** `MNU_`, `ORD_`, `PAY_`, `DLV_`, `CUS_`, `ADM_`, `CHT_`, `ACC_`.
Table names equal entity names (`MNU_Products`, `ORD_Orders`, …) — except Identity tables (`AspNetUsers`, …).

**DTO rule:** list screens get a lightweight `XxxListDTO` (no `byte[]`, no navigation properties).
Full entities are loaded only for single-record edit or detail screens.

**Soft delete:** almost nothing is hard-deleted. `IsActive = false` is the delete. Real `Remove()`
exists only for `MNU_SetMenuItems` (combo line removal) and admin log clearing.

**Time:** all timestamps are server-local `DateTime.Now`. There is no UTC conversion anywhere.

### 4.2 Enums (all in `Restaurant.Domain/Global.cs` unless noted)

```csharp
OrderType     { DineIn=1, Parcel=2, Delivery=3 }
OrderStatus   { Pending=1, Confirmed=2, Preparing=3, Ready=4,
                OutForDelivery=5, Delivered=6, Completed=7, Cancelled=8 }
PaymentStatus { Unpaid=1, Partial=2, Paid=3, Refunded=4 }
PaymentMethod { Cash=1, Card=2, Online=3, Split=4 }
DiscountType  { Percentage=1, Fixed=2 }
DiscountScope { Order=1, Product=2, SetMenu=3 }   // stored, currently NOT enforced (see §18)
```

`Restaurant.Domain/ACC/ACC_Expense.cs`:

```csharp
ExpenseKind { Purchase=1, Daily=2, Monthly=3 }
```

`Restaurant.Domain/CHT/CHT_Chat.cs`:

```csharp
MessageSender { Customer=1, Staff=2 }
MessageStatus { Sent=1, Received=2 }
```

> **`OrderType.Parcel` == self-pickup.** There is no separate "Takeaway" type. Counter takeaway and
> online self-pickup share `Parcel`; the discriminator for "came from the website" is the boolean
> `ORD_Order.PlacedOnline`, not the type.

### 4.3 Entity catalogue

#### MENU — `MNU_Catalog.cs`

| Entity | Key fields | Notes |
|---|---|---|
| `MNU_Category` | `Name`, `ImageUrl?`, `DisplayOrder`, `IsActive` | Nav: `Products`. Ordered by `DisplayOrder, Name` |
| `MNU_Product` | `Name`, `Description?`, `Price`, `CategoryId`, `ImageUrl?`, `HasSize`, `ImageData byte[]?`, `ImageContentType?`, `AvailableFrom TimeSpan?`, `AvailableTo TimeSpan?`, `IsActive` | Nav: `Category`, `Sizes`. `AvailableFrom/To` = **daily serving window** (e.g. breakfast 07:00–11:00) |
| `MNU_ProductSize` | `ProductId`, `SizeName` (default `"S"`), `AdditionalPrice`, `IsActive` | Price is *additive*: unit price = `Product.Price + Size.AdditionalPrice` |
| `MNU_Addon` | `Name`, `Price`, `IsActive` | Standalone price list; **not selectable in cart/POS today** (see §18) |
| `MNU_SetMenu` | `Name`, `Description?`, `Price`, `ImageUrl?`, `ImageData byte[]?`, `ImageContentType?`, `IsActive` | Combo; price is a single bundle price |
| `MNU_SetMenuItem` | `SetMenuId`, `ProductId`, `Quantity`, `IsActive` | The combo's contents; only row type that is hard-deleted |

DTOs: `MNU_ProductListDTO` (adds `CategoryName`, `HasImage`, and computed
`HasAvailabilityWindow` / `AvailabilityWindowLabel` / `IsAvailableNow`), `MNU_SetMenuListDTO`
(`ItemCount`, `HasImage`), `MNU_SetMenuContentDTO` (`Label` → `"Burger × 2"`).

#### ORD — `ORD_Order.cs`

| Entity | Key fields | Notes |
|---|---|---|
| `ORD_Table` | `TableNo`, `Capacity`, `IsOccupied`, `IsActive` | `IsOccupied` exists but is **not** maintained by any code path |
| `ORD_Order` | `OrderNumber` (unique), `OrderType`, `OrderStatus`, `PaymentStatus`, `TableId?`, `CustomerId?` (Identity id), `DeliveryManId?`, `SubTotal`, `DiscountAmount`, `TaxAmount`, `TotalAmount`, `Notes?`, `CreatedByUserId?` (**actually stores the username**, not an id), `PickupTime?`, `PickupCode?`, `DeliveryAddress?`, `DeliveryPhone?`, `DeliveryLandmark?`, `ReadyAt?`, `PickupDeadline?`, `PrepaymentRequired`, `PlacedOnline`, `IsActive` | Fulfilment fields are a **frozen snapshot** so a later profile edit cannot rewrite a receipt |
| `ORD_OrderItem` | `OrderId`, `ProductId?`, `SetMenuId?`, `Quantity`, `UnitPrice`, `SelectedSizeId?`, `SelectedAddonsJson?`, `ItemDiscountAmount`, `LineTotal`, `KitchenNote?` | Exactly one of `ProductId`/`SetMenuId` must be set |
| `ORD_OrderStatusHistory` | `OrderId`, `FromStatus`, `ToStatus`, `ChangedBy`, `ChangedAt`, `Reason?` | Append-only audit of the state machine |

`ORD_Order` also carries **`[NotMapped]` display fields** filled by `ORDOrderManager.GetOrder()`:
`TableName`, `TableCapacity`, `CustomerName`, `CustomerPhone`, `DeliveryManName`, `AmountPaid`,
and computed `BalanceDue => Max(0, TotalAmount - AmountPaid)`.

`ORD_OrderItem` likewise: `ItemName`, `SizeName`, `AddonNames`.

`ORD_OrderListDTO` is the workhorse read model: `OrderNumber`, `OrderType`/`OrderStatus`/`PaymentStatus`
**as strings**, `TableNo?`, `CustomerName?`, `IsOnlineOrder`/`PlacedOnline`, `TotalAmount`, `RecordedOn`,
`PickupTime?`, `ReadyAt?`, `PickupDeadline?`, `PrepaymentRequired`, `DeliveryManId?`, `DeliveryManName?`,
`DeliveryAddress?`, `DeliveryPhone?`, `DeliveryLandmark?`.

#### PAY — `PAY_Finance.cs`

| Entity | Key fields |
|---|---|
| `PAY_Payment` | `OrderId`, `Amount`, `PaymentMethod`, `TransactionId?`, `Status` (string, default `"Completed"`), `PaidAt?`, `PaidBy?` |
| `PAY_Discount` | `Name`, `Code?`, `DiscountType`, `Value`, `Scope`, `MinPurchaseAmount`, `MaxDiscountAmount`, `ValidFrom`, `ValidTo`, `ApplicableRole?`, `IsActive` |

DTOs: `PAY_PaymentListDTO` (`OrderNumber`, `PaymentMethod` as string), `PAY_DiscountListDTO`.

#### DLV — `DLV_DeliveryMan.cs`

| Entity | Key fields |
|---|---|
| `DLV_DeliveryMan` | `UserId` (Identity id — **not** a FK constraint), `VehicleType`, `IsAvailable`, `CurrentLat?`, `CurrentLng?`, `IsActive` |

`DLV_DeliveryManListDTO` adds `DisplayName`, `ActiveOrderCount`, computed `IsIdle`
(`IsAvailable && ActiveOrderCount == 0`) and `LoadLabel` (`"Karim (bike · 2 active)"`).

#### CUS — `CUS_CustomerProfile.cs`

| Entity | Key fields |
|---|---|
| `CUS_CustomerProfile` | `UserId` (**unique index**), `Phone`, `Address`, `Landmark?` |

One profile per Identity user, upserted by `SaveProfile` (insert-or-update, never duplicates).

#### ACC — `ACC_Expense.cs`

| Entity | Key fields |
|---|---|
| `ACC_Expense` | `Kind`, `ExpenseDate`, `Category`, `ItemName`, `Quantity?`, `Unit?`, `UnitPrice`, `Amount`, `Vendor?`, `PaymentMethod`, `Notes?` |
| `ACC_CashSetting` | `OpeningCash`, `OpeningDate` — **single row** (first by Id); cash-drawer baseline |

Reporting DTOs: `ACC_ExpenseListDTO` (+`KindLabel`, `QuantityLabel`), `ACC_CategoryTotalDTO`,
`ACC_DailyTotalDTO`, `ACC_MonthTotalDTO` (+`Profit`, `Label`), `ACC_SummaryDTO` (the whole finance screen).

#### ADM — `ADM_AuditLog.cs`, `ADM_ErrorLog.cs`, `ADM_UserMenuPermission.cs`, `ADM_ProjectDocument.cs`

| Entity | Key fields |
|---|---|
| `ADM_AuditLog` | `EntityName`, `EntityId`, `Action`, `OldValues?`, `NewValues?`, `UserId?`, `Timestamp` |
| `ADM_ErrorLog` | see `IADMErrorLog`; written by `WebDbLogger.CriticalEntry` |
| `ADM_UserMenuPermission` | `UserId`, `MenuKey`, `IsAllowed` — unique index `(UserId, MenuKey)`, cascade delete with user |
| `ADM_ProjectDocument` | `DocumentType`, `Title`, `FileName`, `ContentType`, `ImageData byte[]`, `DisplayOrder` |

`DocumentType` keys (landing page image slots): `Hero`, `CateringBg`, `CateringCard`, `FoodTruckBg`,
`FoodTruckCard`, `FoodGallery`, `LocationGallery`, `FeaturedItem` — each with a human label in
`DocumentType.Labels`.

#### CHT — `CHT_Chat.cs`

| Entity | Key fields |
|---|---|
| `CHT_Conversation` | `CustomerId` (**unique index**), `CustomerName`, `UnreadByStaff`, `UnreadByCustomer`, `LastMessageAt`, `LastMessagePreview` |
| `CHT_Message` | `ConversationId`, `Sender`, `SenderUserId`, `SenderName`, `Body`, `Status` |

#### Identity

`ApplicationUser : IdentityUser` adds `FullName`, `RefreshToken`, `RefreshTokenExpiryTime`.
`JwtTokenService` exists for a future mobile/API client; the web app itself is cookie-only.

### 4.4 Entity relationship map

```
                        ┌──────────────────┐
                        │  MNU_Categories  │
                        └────────┬─────────┘
                                 │ 1..*            (DeleteBehavior.Restrict)
                        ┌────────▼─────────┐
                        │   MNU_Products   │
                        └───┬──────────┬───┘
              1..* (Cascade) │          │ 1..*  (via MNU_SetMenuItems)
                  ┌─────────▼───────┐  │
                  │ MNU_ProductSizes│  │
                  └─────────────────┘  │
                        ┌──────────────▼──────┐        ┌──────────────┐
                        │  MNU_SetMenuItems   │◀───────│ MNU_SetMenus │
                        └─────────────────────┘ 1..*   └──────────────┘
                                                            (Cascade)

  ORD_Tables ──?1──▶ ORD_Orders ◀──?1── AspNetUsers (CustomerId, no FK constraint)
                        │  │  │
                        │  │  └──?1──▶ DLV_DeliveryMen (DeliveryManId, Restrict)
                        │  │
                        │  ├──1..*──▶ ORD_OrderItems              (Cascade)
                        │  ├──1..*──▶ ORD_OrderStatusHistories    (Cascade)
                        │  └──1..*──▶ PAY_Payments                (Restrict)

  DLV_DeliveryMen ──1..*──▶ AspNetUsers (UserId, no FK constraint)
  CUS_CustomerProfiles ──1:1──▶ AspNetUsers (unique index on UserId)
  ADM_UserMenuPermissions ──*:1──▶ AspNetUsers (Cascade)
  CHT_Conversations ──1:1──▶ AspNetUsers (CustomerId, unique)
  CHT_Conversations ──1..*──▶ CHT_Messages (Cascade)

  Standalone (no FK): PAY_Discounts, ACC_Expenses, ACC_CashSettings,
                      ADM_AuditLogs, ADM_ErrorLogs, ADM_ProjectDocuments, MNU_Addons
```

**Indexes declared in `OnModelCreating`**

| Index | Purpose |
|---|---|
| `ORD_Orders.OrderNumber` unique | receipt / lookup key |
| `CUS_CustomerProfiles.UserId` unique | one profile per customer |
| `ADM_UserMenuPermissions (UserId, MenuKey)` unique | one override row per menu per user |
| `ACC_Expenses (ExpenseDate, Kind)` | finance date-range + kind filtering |
| `CHT_Conversations.CustomerId` unique | one thread per customer |

**No FK constraints** for `ORD_Order.CustomerId` → `AspNetUsers.Id` nor `DLV_DeliveryMan.UserId` →
`AspNetUsers.Id`. Managers join on those ids manually (`from u in Users ... DefaultIfEmpty()`).

---

## 5. Pure domain rule classes (no DB, unit-testable)

These are the parts an AI should reuse instead of re-deriving rules. **All four are static, side-effect free.**

### 5.1 `MNU_Availability` — daily serving windows

```csharp
bool   IsAvailableAt(TimeSpan? from, TimeSpan? to, TimeSpan now)
string DescribeWindow(TimeSpan? from, TimeSpan? to)   // "All day" | "From 7:00 AM" | "Until 11:00 AM" | "7:00 AM – 11:00 AM"
string Format(TimeSpan value)                          // "h:mm tt"
```

Semantics:
- both null → always available
- only `from` → from that time until midnight
- only `to` → from midnight until that time
- `from == to` → treated as **all day** (not zero-length)
- `from < to` → `now >= from && now < to`
- `from > to` → **crosses midnight**: `now >= from || now < to` (e.g. 22:00–02:00)

Enforced in three places: customer menu (card disabled), POS (`PlaceOrderAsync` blocks the whole order),
and `ORDOrderManager.CreateOrder` (server-side re-check, throws `InvalidOperationException` with the
product name and its window).

### 5.2 `ORD_Fulfillment` — pickup / delivery policy

```csharp
const int PickupHoldHours          = 8;    // hold window after the order is marked Ready
const int MinimumPickupLeadMinutes = 30;   // kitchen lead time
const int MaxPickupDaysAhead       = 7;    // furthest bookable slot

bool     IsPickup(OrderType t) => t == OrderType.Parcel;
string   Label(OrderType)      // "Dine-in" | "Self pickup" | "Home delivery"
string   ShortLabel(OrderType) // "Dine-in" | "Pickup" | "Delivery"
string   Icon(OrderType)       // "◉" | "◈" | "➤"
string   PaymentPolicy(OrderType)
DateTime PickupDeadlineFrom(DateTime readyAt) => readyAt.AddHours(8)
DateTime RoundUpToQuarterHour(DateTime)       // slots always land on :00/:15/:30/:45
DateTime EarliestPickupAt(DateTime now)       // RoundUpToQuarterHour(now + 30 min)
string   NewPickupCode()                      // 6 chars, alphabet "23456789ABCDEFGHJKLMNPQRSTUVWXYZ" (no 0/O/I/1)
string   HoldWindowText
IReadOnlyList<int> ParseAddonIds(string? json) // accepts "[3,7]" AND legacy "3,7"; ignores <=0 / non-numeric
```

### 5.3 `DLV_Dispatch` — who may be assigned what

```csharp
OrderStatus[] CompletedStatuses     = { Delivered, Completed, Cancelled };  // no longer occupy a rider
OrderStatus[] AllowedStatusChanges  = { OutForDelivery, Delivered, Completed };

bool   CanBeAssigned(string? orderType, string? orderStatus)
       // true only for OrderType == Delivery AND status not in {Delivered, Completed, Cancelled}
bool   NeedsRider(ORD_OrderListDTO o) => o.DeliveryManId is null && CanBeAssigned(...)
bool   IsSelectable(DLV_DeliveryManListDTO r) => r.IsAvailable
string WaitingReason(string? status)
```

### 5.4 `ACC_Catalog` — finance pick-lists (in code, no lookup tables)

`PurchaseCategories[12]` (Meat & Poultry, Fish & Seafood, Vegetables, Fruits, Rice & Flour, Oil & Spices,
Dairy & Eggs, Ice & Water, Beverages, Packaging, Cleaning, Other stock),
`DailyCategories[8]` (Transport, Gas / Fuel, Tea & Snacks, Repairs, Tips, Market misc, Staff food, Other daily),
`MonthlyCategories[10]` (Staff salary, Shop rent, Electricity bill, Internet bill, Water bill, Gas bill,
Mobile bill, Loan / EMI, Marketing, Other monthly),
`Units[10]` (kg, gram, piece, dozen, litre, ml, bag, box, packet, bottle).
Helpers: `Categories(kind)`, `KindLabel(kind)`, `KindIcon(kind)` (🛒 / ☕ / 🧾).

### 5.5 `AppMenus` + `AppConstants` (in `Restaurant.Common`)

`AppMenus` is the **single source of truth for the sidebar**: key, group, label, path, default roles,
and path aliases (child/edit/detail pages that belong to the same menu item). See §8.3 for the full table.
`AppConstants` holds role names, seed credentials, the cashier discount cap and invoice branding.

---

## 6. Data access layer

### 6.1 `BaseDataManager` — every manager inherits this

```csharp
public abstract class BaseDataManager
{
    private readonly IDbContextFactory<RestaurantDbConModel> _contextFactory;
    protected RestaurantDbConModel NewContext() => _contextFactory.CreateDbContext();
}
```

**Why a factory, not a scoped context:** Blazor Server keeps one DI scope (and therefore one
`DbContext`) alive for the whole user circuit. Timers, `Task.Run`, and rapid clicks then hit
*"A second operation was started on this context instance."* Every manager method therefore opens a
short-lived context with `using var db = NewContext();`.

Helpers available to subclasses:

| Helper | Behaviour |
|---|---|
| `FindEntity<T>(int id)` | `Set<T>().Find` |
| `GetEntityFirstRowData<T>(predicate)` / `GetEntityListData<T>(predicate)` / `GetEntityListData<T>()` | tracked reads |
| `GetAllEntitiesNoTracking<T>()` | `AsNoTracking().ToList()` |
| `GetListData<T>(string sql)` | raw ADO reader → `List<T>`, maps columns to properties by name (case-insensitive), handles enums and `Convert.ChangeType`. **This is how stored procedures are called** |
| `AddEntity<T>` / `UpdateEntity<T>` / `AddUpdateEntity<T>` / `RemoveEntity<T>` | save + optional detach |
| `WriteAuditLog(entity, id, action, old, new, userId)` | inserts `ADM_AuditLog` |
| `GetNextOrderNumber()` | `"ORD-" + yyMMdd` prefix, then `EXEC GetNextOrderNumber @prefix` → `{prefix}-{n:D4}` |

### 6.2 Manager pattern (non-negotiable)

```csharp
public IList<MNU_Category> GetAllCategories()
{
    try
    {
        using var _dbContext = NewContext();
        return _dbContext.MNU_Categories
            .AsNoTracking()
            .OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
            .ToList();
    }
    catch (Exception ex)
    {
        Debug.WriteLine(ex.ToString());   // always log locally first
        throw;                            // always rethrow — never swallow
    }
}
```

- `AsNoTracking()` on every read-only query.
- `#region ModuleName` inside each manager.
- Heavy list screens may use a stored procedure via `GetListData<T>("EXEC Proc")`.
- Business rules live **here**, not in pages. Pages only validate form input and orchestrate.

### 6.3 Stored procedures (`Misc/StoredProcedures.sql`, run manually)

| Procedure | Used by | Notes |
|---|---|---|
| `GetAllProducts` | legacy | **No longer used** — `GetAllProducts()` was rewritten as an EF projection so the serving-window columns are always present |
| `GetAllSetMenus` | `MNUCatalogManager.GetAllSetMenus` | set menus + `ItemCount` + `HasImage` |
| `GetAllPayments` | `PAYFinanceManager.GetAllPayments` | joins order number; maps method int → text |
| `GetAllDiscounts` | `PAYFinanceManager.GetAllDiscounts` | returns `DiscountType`/`Scope` as ints; manager converts to names |
| `GetAllDeliveryMen` | `DLVDeliveryManager.GetAllDeliveryMen` | returns Id/UserId/DisplayName/VehicleType/IsAvailable **only** — no lat/lng, no `ActiveOrderCount` (see §18) |
| `GetNextOrderNumber @prefix` | `BaseDataManager.GetNextOrderNumber` | `MAX(RIGHT(OrderNumber,4)) + 1` |
| `GetCustomerProfile @userId` | legacy | manager uses EF instead |
| `GetMyOrders @userId` | legacy | manager uses EF instead |
| `GetAssignedDeliveryMan @orderId` | legacy | manager uses EF instead |

### 6.4 DI (`DependencyInjection.AddDataAccess`)

```csharp
services.AddDbContextFactory<RestaurantDbConModel>(o => o.UseSqlServer(cs));
services.AddScoped<RestaurantDbConModel>(sp =>
    sp.GetRequiredService<IDbContextFactory<RestaurantDbConModel>>().CreateDbContext()); // for Identity stores
services.AddIdentity<ApplicationUser, IdentityRole>(...).AddEntityFrameworkStores<...>().AddDefaultTokenProviders();
services.ConfigureApplicationCookie(o => { o.LoginPath = "/Security/Login"; o.LogoutPath = "/auth/logout";
                                           o.AccessDeniedPath = "/Security/AccessDenied"; });
services.AddScoped<IMNUCatalog, MNUCatalogManager>();   // one line per module
// IORDOrder, IPAYFinance, IDLVDelivery, ICUSCustomer, IACCAccounts, ICHTChat,
// IADMAudit, IADMErrorLog, IADMUserMenu, IADMProjectDocument
```

---

## 7. Business logic by module

### 7.1 Catalog (MENU)

- Categories are read ordered by `DisplayOrder, Name`; the customer menu additionally filters `IsActive`.
- `GetAllProducts()` returns **only active products**, projected with category name, `HasImage`, and the
  serving window. Customer menu filters `IsActive` again client-side.
- Product delete = `IsActive = false` (there is no delete method on `IMNUCatalog`).
- Product/set-menu images are `byte[]` in the DB (`ImageData` + `ImageContentType`), max **5 MB**,
  uploaded via `IBrowserFile` in `MNUProductEdit` / `MNUSetMenuEdit`, served by
  `/api/product-image/{id}` and `/api/setmenu-image/{id}`.
- Sizes: `GetProductSizes(productId)` returns active sizes; the price rule is always
  `Product.Price + Size.AdditionalPrice`.
- Set menus: `GetAllSetMenus()` (via SP) + `GetAllSetMenuContents()` (one query for every combo,
  grouped by `SetMenuId` in the page) so the combo card can print "Burger × 2, Fries × 1".
- Tables: `GetAllTables()` / `Create` / `Update`. `IsOccupied` is never toggled by any flow.

### 7.2 Order creation — the pricing engine (`ORDOrderManager.CreateOrder`)

Signature: `CreateOrder(ORD_Order order, IList<ORD_OrderItem> items, string userName,
decimal? discountAmount = null, decimal? taxRate = null)`

**Step 1 — structural guards**

| Rule | Exception message |
|---|---|
| `DineIn` requires `TableId` | "Dine-In orders require a table." |
| `Delivery` requires `CustomerId` | "Delivery orders require a customer." |
| Online `Parcel` requires `PickupTime` | "Please choose a pickup time." |
| Pickup slot inside `[now + 30 min, now + 7 days]` | "Pickup time must be between … and …" |
| Online `Delivery` requires `DeliveryAddress` | "Delivery address is required." |

If the order is an online parcel, the manager also **generates `PickupCode`** (if missing) and forces
`PrepaymentRequired = true`.

**Step 2 — numbering & status reset**

```
OrderNumber  = GetNextOrderNumber()      // ORD-yyMMdd-0001
OrderStatus  = Pending                   // always, regardless of what the caller passed
PaymentStatus= Unpaid
RecordedOn   = DateTime.Now
RecordedBy   = userName
CreatedByUserId = userName               // NOTE: stores the username, not an id
```

**Step 3 — per-line price resolution (server-side, never trusts the client)**

- Product line: load product (throw "Product not found."), **re-check the serving window**
  (throw `"'{Name}' is not available right now ({window})."`), `unitPrice = product.Price`,
  then `+ size.AdditionalPrice` when `SelectedSizeId` is set.
- Set-menu line: `unitPrice = setMenu.Price` (no size, no add-ons).
- `LineTotal = unitPrice * Quantity - ItemDiscountAmount`
- A line with neither `ProductId` nor `SetMenuId` throws
  "Every order item must reference a product or set menu."

**Step 4 — totals**

```
SubTotal     = Σ (UnitPrice × Quantity)          // BEFORE discount
TaxRate      = taxRate ?? 0.05                    // 5% default
Discount     = discountAmount (validated) OR Σ ItemDiscountAmount
TaxAmount    = (SubTotal − Discount) × TaxRate
TotalAmount  = SubTotal − Discount + TaxAmount
```

Discount validation: negative → "Discount cannot be negative."; `> SubTotal` → "Discount cannot exceed
the subtotal."; tax outside `[0,1]` → "Tax rate must be between 0% and 100%."

**Step 5 — order-level discount allocation to lines** (so receipts can show per-line discounts):

```
remaining = discount
foreach item (in order):
    lineGross = UnitPrice × Quantity
    share     = (item is last) ? remaining : Min(remaining, lineGross)
    item.ItemDiscountAmount = share
    item.LineTotal          = lineGross − share
    remaining              -= share
```

**Step 6 — history + insert.** One `ORD_OrderStatusHistory` row is written:
`Pending → Pending`, reason `"Order created"`. Then `SaveChanges()`.

### 7.3 Order status machine

```
        ┌─────────┐  accept   ┌───────────┐  start   ┌───────────┐  ready  ┌───────┐
        │ Pending │──────────▶│ Confirmed │─────────▶│ Preparing │────────▶│ Ready │
        └────┬────┘           └───────────┘          └───────────┘         └───┬───┘
             │ cancel (customer, staff)                                        │
             ▼                                        delivery + rider assigned│
        ┌───────────┐                                                        ▼
        │ Cancelled │◀───────────────────────────────────────────  ┌────────────────┐
        └───────────┘                                               │ OutForDelivery │
                                                                    └───────┬────────┘
                                                                            │ delivered
                        ┌───────────┐        ┌───────────┐                    │
                        │ Completed │◀───────│ Delivered │◀───────────────────┘
                        └───────────┘        └───────────┘
```

Who moves what:

| Surface | Allowed transitions |
|---|---|
| Kitchen Board | `Pending→Confirmed→Preparing→Ready` only (`NextStatusFor`). Cannot cancel. |
| Order Board (Online / Counter) | full chain, incl. `Ready → OutForDelivery` (delivery) or `Ready → Completed` (dine-in/pickup), plus `Cancel` |
| Order Detail (staff) | free choice of any `OrderStatus` via dropdown, **except**: cannot set `Confirmed` on a prepaid-required order that is still `Unpaid` |
| Delivery Board | `OutForDelivery`, `Delivered`, `Completed` (`DLV_Dispatch.AllowedStatusChanges`) |
| Customer (Track Order) | `Cancel` only while `Pending` (via `UpdateOrderStatus`) |
| Customer (My Orders) | `CancelMyOrder` — manager-side guard: only `Pending`, otherwise throws "already confirmed … contact support" |

**Side effects of `UpdateOrderStatus`:**

- `newStatus == Ready` → `ReadyAt ??= now`; if `OrderType == Parcel` → `PickupDeadline ??= ReadyAt + 8h`
  (the hold window starts when the **kitchen** marks it ready, not when the customer ordered).
- Always writes one `ORD_OrderStatusHistory` row **and** one `ADM_AuditLog`
  (`EntityName = "ORD_Order"`, `Action = "StatusChanged"`, old/new status).

### 7.4 Dispatch (Delivery Board)

`AssignDeliveryMan(orderId, deliveryManId, userName)` guards, in order:

1. `Parcel` **or** any order with a `PickupTime` → throw
   "This is a self-pickup order. It is collected at the counter and cannot be assigned to a delivery man."
2. not `Delivery` → "Only delivery orders can be assigned to a delivery man."
3. status in `{Cancelled, Completed, Delivered}` → "Cannot assign a {status} order. Reopen it first."
4. rider missing → "Delivery man not found."; rider inactive → "This delivery man is inactive."
5. already assigned to this rider → return `true` (no write)

Then: `DeliveryManId = rider`; **`Ready → OutForDelivery`, any other status kept as-is**; exactly one
status-history row (`"Delivery man assigned"` / `"Delivery man reassigned"`) and one audit row
(`DeliveryManAssigned` / `DeliveryManReassigned`).
**Callers must not also call `UpdateOrderStatus`** — that would duplicate history.

`UnassignDeliveryMan(orderId, userName, reason)`: no-op if unassigned; `Delivered` cannot be unassigned;
clears the rider and demotes `OutForDelivery → Ready` so the order returns to the dispatch pool;
writes history (`reason` default `"Delivery man unassigned"`) + audit `DeliveryManUnassigned`.

Board queries:

| Method | Filter |
|---|---|
| `GetReadyForDeliveryOrders()` | `Delivery`, `Ready`, no rider, `IsActive` — the assignable list |
| `GetAwaitingDispatchOrders()` | `Delivery`, no rider, status in `{Pending, Confirmed, Preparing}` — visible but not yet assignable |
| `GetActiveDeliveryOrders(manId?)` | `Delivery`, rider set, not in `{Delivered, Completed, Cancelled}` |
| `GetDeliveryMenWithLoad()` | active riders + `DisplayName` + `ActiveOrderCount`, ordered by `IsIdle desc, load asc, name` |
| `GetAssignedOrders(manId)` | rider's live orders (rider "My Location" page) |

Rider-side: `/DLV/MyLocation` lets the rider set `CurrentLat/CurrentLng` (`UpdateLocation`) and mark an
`OutForDelivery` order `Delivered`; the customer's tracking page then shows a live OpenStreetMap link.

### 7.5 Payments (`PAYFinanceManager`)

`RecordPayment(orderId, amount, method, transactionId?, userName)`:

- `amount <= 0` → throw "Payment amount must be greater than zero."
- inserts a `PAY_Payment` (`Status = "Completed"`, `PaidAt = now`, `PaidBy = userName`)
- recomputes `order.PaymentStatus`: `Σ payments >= TotalAmount ? Paid : Partial`
- writes an `ADM_AuditLog` (`Action = "PaymentRecorded"`, `NewValues = "{amount:C} by {user}"`)

There is **no refund flow** in code (`PaymentStatus.Refunded` exists but is never set).
Split payments are supported *implicitly*: just record multiple payments against one order.

`InvoiceModel` (Web) derives everything: `PaidAmount = Σ payments`, `DueAmount = max(0, total − paid)`,
`ChangeAmount = max(0, paid − total)`, `PaymentStatusLabel = PAID | PARTIAL | UNPAID`.
Totals are never stored twice.

### 7.6 Discounts (`PAYFinanceManager.CalculateDiscount`)

Eligibility pipeline — **returns 0** (silently) if any check fails:

1. discount missing or `!IsActive`
2. `now` outside `[ValidFrom, ValidTo]`
3. `subTotal < MinPurchaseAmount`
4. `ApplicableRole` set and not equal to the caller's role

Then:

```
value = (Type == Percentage) ? subTotal × Value / 100 : Value
if (MaxDiscountAmount > 0) value = Min(value, MaxDiscountAmount)
value = Min(value, subTotal)                                  // never exceed the bill
if (role == "Cashier") value = Min(value, subTotal × 10 / 100) // hard cap
return Round(value, 2)
```

`Scope` (`Order` / `Product` / `SetMenu`) is persisted and displayed but **not enforced** — discounts are
always applied at order level.

### 7.7 Customer self-service (`CUSCustomerManager`)

| Method | Rule |
|---|---|
| `GetProfile(userId)` | single row by `UserId` |
| `SaveProfile(entity)` | insert-or-update by `UserId`; update only Phone/Address/Landmark |
| `GetMyOrders(userId)` | all orders where `CustomerId == userId`, newest first |
| `GetMyOrder(orderId, userId)` | **ownership enforced in the WHERE clause** — a customer cannot load someone else's order |
| `CancelMyOrder(orderId, userId)` | ownership + `Pending` only; writes history with `ChangedBy = userId`, reason `"Cancelled by customer"` |
| `GetAssignedDeliveryMan(orderId)` | rider + live coordinates for the tracking page |

### 7.8 Accounts / Money & Profit (`ACCAccountsManager`)

**Expense kinds:** `Purchase` (stock: chicken, beef, ice, water…), `Daily` (small everyday spends),
`Monthly` (recurring bills: salary, rent, utilities). Purchases keep `Quantity` + `Unit` + `UnitPrice`
so the owner can see *how much* was bought; daily/monthly normally leave them empty.

`SaveExpense` validation (throws `InvalidOperationException`):
valid `Kind`; `ExpenseDate != default`; `Category` non-empty; `ItemName` non-empty; `Amount > 0`;
`Quantity > 0` if present; `UnitPrice >= 0`. On update only the editable fields are copied
(`CopyEditableFields`), never `Id`/`RecordedOn`.

`DeleteExpense` = soft delete (`IsActive = false`).

`CopyPreviousMonthBills(month)`:
- refuses if the target month already has **any** active monthly bill (returns 0)
- copies every active monthly bill from the previous month, clamping the day to
  `Min(originalDay, DaysInMonth(target))`
- returns the number copied

**Cash drawer** (`ACC_CashSetting`, single row):

```
CashInHand = OpeningCash + CashInAllTime − CashOutAllTime
CashInAllTime  = Σ PAY_Payments (Completed, Cash, PaidAt >= OpeningDate, order not cancelled)
CashOutAllTime = Σ ACC_Expenses (Cash, ExpenseDate >= OpeningDate)
```

**`GetSummary(month)`** (drives `/ACC/Finance` and `/ACC/MonthlyReport`):

| Figure | Definition |
|---|---|
| `Sales` | Σ `TotalAmount` of non-cancelled orders with `RecordedOn` inside the month |
| `Collected` | Σ completed payments with `PaidAt` inside the month |
| `Expenses` / `Purchases` / `DailyExpenses` / `MonthlyExpenses` | expenses in month, split by kind |
| `Profit` | `Sales − Expenses` (computed property) |
| `Margin` | `Profit / Sales × 100` (0 when no sales) |
| `TodaySales` / `TodayExpenses` | same, for today |
| `CashInHand`, `CashInToday`, `CashOutToday` | drawer maths above |
| `Categories` | expense mix for the month + `Share` % of total |
| `Trend` | one row per day of the month, up to today for the current month |
| `Months` | **6 months** of Sales/Expenses/Profit ending at the selected month |
| `Recent` | latest 10 expenses |
| `MonthlyBillCount` / `PreviousMonthlyBillCount` | used to prompt "copy last month's bills" |

Order data is loaded once for `[monthStart − 5 months, monthEnd)` and aggregated in memory.

### 7.9 Support chat (`CHTChatManager` + `ChatHub`)

- One conversation per customer (`GetOrCreateConversation` by `CustomerId`).
- `SendMessage` appends the message, then updates the conversation summary:
  `LastMessageAt`, `LastMessagePreview` (truncated at 80 chars + `"…"`), and increments
  `UnreadByStaff` (customer sent) or `UnreadByCustomer` (staff replied).
- `MarkReadByStaff` / `MarkReadByCustomer` bulk-update the *other* party's `Sent` messages to `Received`
  and zero the corresponding unread counter (`ExecuteUpdate`).
- Hub groups: `"staff"` (all staff) and `"customer_{userId}"` (one customer).

| Hub method (client → server) | Broadcast |
|---|---|
| `JoinStaff()` | joins `staff` |
| `JoinCustomer(customerId)` | joins `customer_{id}` |
| `CustomerMessage(convId, name, body, senderId, msgId, sentAt)` | `ReceiveCustomerMessage` → `staff` |
| `StaffReply(convId, customerId, staffName, body, msgId, sentAt)` | `ReceiveStaffReply` → that customer, **and** `StaffReplySent` → `staff` |
| `ConversationUpdated(convId, unread)` | `ConversationUpdated` → `staff` |
| `MessagesReadByStaff(customerId, convId)` | `MessagesRead` → that customer |

`KitchenHub` is separate and trivial: `SendNewOrder(orderNumber, message)` → `NewOrderAlert` to **all**
clients; called from `ORDOrderNew` (POS) and `CUSCheckout` (online). The kitchen board itself polls every
10 s rather than subscribing.

### 7.10 Administration

| Manager | Behaviour |
|---|---|
| `ADMAuditManager` | `GetRecentAuditLogs(take=100)`, `DeleteAuditLog`, `ClearAuditLogs` |
| `ADMErrorLogManager` | `GetRecentErrorLogs(take=200)`, `LogError`, `Delete`, `Clear` |
| `ADMUserMenuManager` | `GetByUserAsync`, `SaveAsync` (wipe + reinsert the user's rows), `ResetAsync` (delete all rows → back to role defaults) |
| `ADMProjectDocumentManager` | CRUD + `UpdateDisplayOrder` for landing images |

`WebDbLogger.CriticalEntry(userName, exception, requestPath)` writes the file log **and** inserts an
`ADM_ErrorLog`. Every page's `catch` calls it before rethrowing or setting a friendly message.

### 7.11 Identity & auth flows

**Login is a real HTTP POST**, not a Blazor form: `/auth/login` reads the posted form (antiforgery token
validated by `UseAntiforgery()`), calls `SignInManager.PasswordSignInAsync(..., lockoutOnFailure: true)`,
writes an audit row, then redirects.

| Outcome | Redirect |
|---|---|
| success, staff role (Admin/Manager/Cashier/DeliveryMan) | `returnUrl` if safe, else `/Dashboard` |
| success, customer | `returnUrl` if it starts with `/CUS/`, else `/` |
| unknown email / wrong password | `/Security/Login?error=invalid` |
| locked out | `?error=locked` (+ audit `LoginLockedOut`) |
| 2FA required | `?error=twofactor` |
| `IsNotAllowed` | `?error=notallowed` |

`returnUrl` is only honoured when it starts with `/` and **not** `//` (open-redirect guard).
Logout is `GET /auth/logout` → `SignOutAsync()` → audit `Logout` → redirect `/`.

**Registration** (`/Security/Register`) — anonymous self-service **or** staff-created accounts:

| Caller | Roles offered |
|---|---|
| anonymous | `Customer` only (no picker shown) |
| Manager | `Manager`, `Cashier`, `DeliveryMan`, `Customer` |
| Admin | all five roles |

On success: Identity user (`UserName = Email`) + role + a `CUS_CustomerProfile` row. If the caller was
anonymous it redirects to `/Security/Login?registered=1&email=…` (preserving `returnUrl`); if a staff
member created it, the form just clears and shows a success line.

**Cookie scheme:** exactly one — `IdentityConstants.ApplicationScheme`. Do not add a second `"Cookies"`
scheme; it silently discards the identity cookie after a reload. JWT bearer is registered for future
API/mobile clients only.

---

## 8. Access control & roles (who can see what)

Access is enforced in **four layers**, and all four must agree:

1. `@attribute [Authorize]` / `[Authorize(Roles = "…")]` / `[AllowAnonymous]` on the page.
2. `MainLayout.CheckAccessAsync` — on every navigation: non-staff users are bounced to `/`; then
   `AppMenus.FindByPath(uri)` resolves the menu key and `IMenuAccessService.IsAllowedAsync(key)` decides;
   failure → redirect `/Security/AccessDenied`.
3. `AppMenus.All[].DefaultRoles` — the role defaults.
4. `ADM_UserMenuPermissions` — per-user DB overrides that **beat** the role defaults.

### 8.1 Roles and what they mean

| Role | Intent | Typical surface |
|---|---|---|
| `Admin` | owner / full control | everything, including creating Admins |
| `Manager` | day-to-day operations + money | catalog, users (except Admin), finance, reports |
| `Cashier` | counter operator | POS, order boards, kitchen board, payments, online orders view; discount capped at **10%** |
| `Customer` | online shopper | landing page, menu, cart, checkout, my orders, tracking, support chat |
| `DeliveryMan` | rider | delivery board, my location, assigned orders |

### 8.2 Capability matrix (derived from `AppMenus.DefaultRoles`)

| Menu item | Admin | Manager | Cashier | Customer | DeliveryMan |
|---|:--:|:--:|:--:|:--:|:--:|
| Categories / Products / Sizes / Addons / Set Menus / Tables | ✅ | ✅ | – | – | – |
| New Order (POS) | ✅ | ✅ | ✅ | – | – |
| Online Orders | ✅ | ✅ | ✅ | – | – |
| Counter / POS Orders | ✅ | ✅ | ✅ | – | – |
| Kitchen Board | ✅ | ✅ | ✅ | – | – |
| Delivery Board | ✅ | ✅ | – | – | ✅ |
| Order Online (`/CUS/Menu`) | ✅ | ✅ | ✅ | ✅ | – |
| My Orders (`/CUS/MyOrders`) | ✅ | ✅ | ✅ | ✅ | – |
| Support Chat (customer view) | – | – | – | ✅ | – |
| My Location (`/DLV/MyLocation`) | ✅ | ✅ | – | – | ✅ |
| User Menu Access | ✅ | ✅ | – | – | – |
| User Management | ✅ | ✅ | – | – | – |
| Payments | ✅ | ✅ | ✅ | – | – |
| Discounts | ✅ | ✅ | – | – | – |
| Money & Profit / Purchases & Expenses / Monthly Report | ✅ | ✅ | – | – | – |
| Delivery Men | ✅ | ✅ | – | – | – |
| Audit Log / Error Logs / Landing Page Images | ✅ | ✅ | – | – | – |
| Customer Support Chat (staff view) | ✅ | ✅ | ✅ | – | ✅ |

**Hard-coded exceptions**

- `ADM.UserMenuAccess` is forced to `true` for Admin and Manager inside
  `MenuAccessService.GetEffectiveAsync` — a per-user override cannot lock them out of it.
- Anonymous visitors get exactly two menus: `SECURITY.Register` and `CUS.CustomerMenu`
  (`IsAllowedAsync` mirrors this).
- `/Dashboard` requires one of `Admin,Manager,Cashier,DeliveryMan`.
- `/CHT/Chat` is `[Authorize(Roles = "Customer")]`.
- `/ADM/DocumentList` is `[Authorize(Roles = "Admin,Manager")]`.
- A non-staff authenticated user hitting a `MainLayout` page is redirected to `/` **before** the menu check.

### 8.3 Menu registry (`AppMenus.All`) — key → label → path → default roles → aliases

| Group | Key | Label | Path | Default roles | Aliases |
|---|---|---|---|---|---|
| MENU | `MENU.CategoryList` | Categories | `/MENU/CategoryList` | A,M | `/MENU/CategoryEdit` |
| MENU | `MENU.ProductList` | Products | `/MENU/ProductList` | A,M | `/MENU/ProductEdit` |
| MENU | `MENU.ProductSizeList` | Product Sizes | `/MENU/ProductSizeList` | A,M | `/MENU/ProductSizeEdit` |
| MENU | `MENU.AddonList` | Addons | `/MENU/AddonList` | A,M | `/MENU/AddonEdit` |
| MENU | `MENU.SetMenuList` | Set Menus | `/MENU/SetMenuList` | A,M | `/MENU/SetMenuEdit` |
| MENU | `MENU.TableList` | Tables | `/MENU/TableList` | A,M | `/MENU/TableEdit` |
| ORDERS | `ORD.OrderNew` | New Order (POS) | `/ORD/OrderNew` | A,M,C | – |
| ORDERS | `ORD.OrderList` | Online Orders | `/ORD/OrderList` | A,M,C | `/ORD/OnlineOrders`, `/ORD/OnlineOrderList`, `/ORD/OrderDetail`, `/ORD/Invoice` |
| ORDERS | `ORD.CounterOrders` | Counter / POS Orders | `/ORD/CounterOrders` | A,M,C | `/ORD/CounterOrderList` |
| ORDERS | `ORD.KitchenBoard` | Kitchen Board | `/ORD/KitchenBoard` | A,M,C | – |
| ORDERS | `DLV.DeliveryBoard` | Delivery Board | `/DLV/DeliveryBoard` | A,M,D | – |
| ONLINE | `CUS.CustomerMenu` | Order Online | `/CUS/Menu` | A,M,C,Cust | `/CUS/Checkout` |
| ONLINE | `CUS.CustomerOrders` | My Orders | `/CUS/MyOrders` | A,M,C,Cust | `/CUS/TrackOrder` |
| ONLINE | `CHT.CustomerChat` | Support Chat | `/CHT/Chat` | Cust | – |
| ONLINE | `DLV.MyLocation` | My Location (Delivery Man) | `/DLV/MyLocation` | A,M,D | – |
| FINANCE | `PAY.PaymentList` | Payments | `/PAY/PaymentList` | A,M,C | – |
| FINANCE | `PAY.DiscountList` | Discounts | `/PAY/DiscountList` | A,M | `/PAY/DiscountEdit` |
| FINANCE | `ACC.Accounts` | Money & Profit | `/ACC/Finance` | A,M | `/ACC/ExpenseEdit` |
| FINANCE | `ACC.ExpenseList` | Purchases & Expenses | `/ACC/ExpenseList` | A,M | – |
| FINANCE | `ACC.MonthlyReport` | Monthly Report | `/ACC/MonthlyReport` | A,M | – |
| ADMIN | `ADM.UserMenuAccess` | User Menu Access | `/ADM/UserMenuAccess` | A,M | – |
| ADMIN | `ADM.UserList` | User Management | `/ADM/UserList` | A,M | – |
| ADMIN | `ADM.DeliveryManList` | Delivery Men | `/DLV/DeliveryManList` | A,M | `/DLV/DeliveryManEdit` |
| ADMIN | `ADM.AuditLogList` | Audit Log | `/ADM/AuditLogList` | A,M | – |
| ADMIN | `ADM.ErrorLogList` | Error Logs | `/ADM/ErrorLogList` | A,M | – |
| ADMIN | `ADM.DocumentList` | Landing Page Images | `/ADM/DocumentList` | A,M | – |
| ADMIN | `CHT.StaffChat` | Customer Support Chat | `/CHT/StaffChat` | A,M,C,D | – |

(A=Admin, M=Manager, C=Cashier, Cust=Customer, D=DeliveryMan.)

### 8.4 Menu resolution algorithm (`MenuAccessService`)

```csharp
GetEffectiveAsync(userId, roles):
    overrides = ADM_UserMenuPermissions.Where(UserId == userId).ToDictionary(MenuKey, IsAllowed)
    foreach menu in AppMenus.All:
        result[menu.Key] = overrides.TryGet(menu.Key) ?? menu.DefaultRoles.Any(roles.Contains)
    if roles has Admin or Manager: result[ADM.UserMenuAccess] = true
```

`FindByPath` normalises the URI (strip query/fragment, trim trailing `/`) and matches the menu's `Path`
**or any alias**, also accepting sub-paths (`path.StartsWith(route + "/")`). That is how
`/ORD/OrderDetail?id=5` resolves to the `ORD.OrderList` permission.

### 8.5 `SecurityPage` — base class for every page

```csharp
public abstract class SecurityPage : ComponentBase
{
    protected AuthenticationStateProvider AuthenticationState;
    protected NavigationManager Navigation;
    protected IJSRuntime JS;

    protected string CurrentUrl  { get; }
    protected string CurrentPath { get; }        // "/MENU/ProductList", no query string

    protected Task<string> CurrentUserNameAsync();
    protected Task<bool>   IsInRoleAsync(string role);
    protected Task<string> CurrentUserIdAsync();
}
```

`LivePageBase : SecurityPage, IAsyncDisposable` adds the 10-second `PeriodicTimer` refresh
(§13). Pages that need a different role probe implement it locally — `ORDOrderNew.CurrentRoleAsync()`
returns the highest-priority role name for discount calculation.

---

## 9. Route inventory

| Route | File | Layout | Auth | Menu key |
|---|---|---|---|---|
| `/` | `Pages/Index.razor` | Landing | Anonymous | – |
| `/Dashboard` | `Pages/Dashboard.razor` | Main | Roles A,M,C,D | – |
| `/Error` | `Pages/Error.razor` | default | Anonymous | – |
| `/Security/Login` | `Pages/Security/Login.razor` | Auth | anonymous | – |
| `/Security/Logout` | `Pages/Security/Logout.razor` | default | anonymous | – |
| `/Security/Register` | `Pages/Security/Register.razor` | Auth | anonymous | `SECURITY.Register` |
| `/Security/AccessDenied` | `Pages/Security/AccessDenied.razor` | default | anonymous | – |
| `/MENU/CategoryList` `/MENU/CategoryEdit` | `Pages/MENU/MNUCategory*` | Main | Authorize | `MENU.CategoryList` |
| `/MENU/ProductList` `/MENU/ProductEdit` | `Pages/MENU/MNUProduct*` | Main | Authorize | `MENU.ProductList` |
| `/MENU/ProductSizeList` `/MENU/ProductSizeEdit` | `Pages/MENU/MNUProductSize*` | Main | Authorize | `MENU.ProductSizeList` |
| `/MENU/AddonList` `/MENU/AddonEdit` | `Pages/MENU/MNUAddon*` | Main | Authorize | `MENU.AddonList` |
| `/MENU/SetMenuList` `/MENU/SetMenuEdit` | `Pages/MENU/MNUSetMenu*` | Main | Authorize | `MENU.SetMenuList` |
| `/MENU/TableList` `/MENU/TableEdit` | `Pages/MENU/MNUTable*` | Main | Authorize | `MENU.TableList` |
| `/ORD/OrderNew` | `Pages/ORD/ORDOrderNew` | Main | Authorize | `ORD.OrderNew` |
| `/ORD/OrderList`, `/ORD/OnlineOrders`, `/ORD/OnlineOrderList` | `Pages/ORD/ORDOrderList` (wrapper, `IsOnline=true`) | Main | Authorize | `ORD.OrderList` |
| `/ORD/CounterOrders`, `/ORD/CounterOrderList` | `Pages/ORD/ORDCounterOrderList` (wrapper, `IsOnline=false`) | Main | Authorize | `ORD.CounterOrders` |
| `/ORD/OrderDetail` (`?id=`) | `Pages/ORD/ORDOrderDetail` | Main | Authorize | `ORD.OrderList` (alias) |
| `/ORD/KitchenBoard` | `Pages/ORD/ORDKitchenBoard` | Main | Authorize | `ORD.KitchenBoard` |
| `/ORD/Invoice` (`?id=`) | `Pages/ORD/ORDInvoice` | **Auth** | Authorize | `ORD.OrderList` (alias) |
| `/PAY/PaymentList` | `Pages/PAY/PAYPaymentList` | Main | Authorize | `PAY.PaymentList` |
| `/PAY/DiscountList` `/PAY/DiscountEdit` | `Pages/PAY/PAYDiscount*` | Main | Authorize | `PAY.DiscountList` |
| `/ACC/Finance` | `Pages/ACC/ACCFinance` | Main | Authorize | `ACC.Accounts` |
| `/ACC/ExpenseList` | `Pages/ACC/ACCExpenseList` | Main | Authorize | `ACC.ExpenseList` |
| `/ACC/ExpenseEdit` (`?id=&kind=`) | `Pages/ACC/ACCExpenseEdit` | Main | Authorize | `ACC.Accounts` (alias) |
| `/ACC/MonthlyReport` | `Pages/ACC/ACCMonthlyReport` | Main | Authorize | `ACC.MonthlyReport` |
| `/DLV/DeliveryBoard` | `Pages/DLV/DLVDeliveryBoard` | Main | Authorize | `DLV.DeliveryBoard` |
| `/DLV/DeliveryManList` `/DLV/DeliveryManEdit` | `Pages/DLV/DLVDeliveryMan*` | Main | Authorize | `ADM.DeliveryManList` |
| `/DLV/MyLocation` | `Pages/DLV/DLVDeliveryLocation` | Main | Authorize | `DLV.MyLocation` |
| `/ADM/UserList` | `Pages/ADM/ADMUserList` | Main | Authorize | `ADM.UserList` |
| `/ADM/UserMenuAccess` | `Pages/ADM/ADMUserMenuAccess` | Main | Authorize | `ADM.UserMenuAccess` |
| `/ADM/AuditLogList` | `Pages/ADM/ADMAuditLogList` | Main | Authorize | `ADM.AuditLogList` |
| `/ADM/ErrorLogList` | `Pages/ADM/ADMErrorLogList` | Main | Authorize | `ADM.ErrorLogList` |
| `/ADM/DocumentList` | `Pages/ADM/ADMDocumentList` | Main | Roles A,M | `ADM.DocumentList` |
| `/CHT/StaffChat` | `Pages/CHT/CHTStaffChat` | Main | Authorize | `CHT.StaffChat` |
| `/CUS/Menu` | `Pages/CUS/CUSMenu` | Landing | **Anonymous** | `CUS.CustomerMenu` |
| `/CUS/Checkout` | `Pages/CUS/CUSCheckout` | Landing | **Anonymous** (sign-in gate inside) | `CUS.CustomerMenu` |
| `/CUS/MyOrders` | `Pages/CUS/CUSMyOrders` | Landing | Authorize | `CUS.CustomerOrders` |
| `/CUS/TrackOrder` (`?id=`) | `Pages/CUS/CUSTrackOrder` | Landing | Authorize | `CUS.CustomerOrders` |
| `/CHT/Chat` | `Pages/CHT/CHTCustomerChat` | Landing | Roles `Customer` | `CHT.CustomerChat` |

**Never hard-code a URL in markup** — use `Navigator.*` (`Pages/Navigator.cs`).

**HTTP endpoints (minimal API)**

| Endpoint | Purpose |
|---|---|
| `POST /auth/login` | cookie sign-in (form post) |
| `GET /auth/logout` | cookie sign-out |
| `GET /api/product-image/{id}` | `MNU_Products.ImageData` |
| `GET /api/setmenu-image/{id}` | `MNU_SetMenus.ImageData` |
| `GET /api/document-image/{id}` | `ADM_ProjectDocuments.ImageData` |
| `/kitchenHub`, `/chatHub` | SignalR |

---

## 10. UI design system

There are **two deliberately separate visual languages**, plus a third family of "transactional" screen
classes. They never bleed into each other because the storefront CSS is scoped under `.tt-site` and the
transactional classes are prefixed per screen.

### 10.1 Language A — staff back-office (`site.css`, `MainLayout`)

Neutral, dense, indigo-accented. Uses Bootstrap grid + Radzen components + Tailwind-ish utility names
implemented in `site.css` (`flex`, `items-center`, `gap-3`, `rounded-xl`, `text-slate-600`, …).

```css
:root {                       /* site.css */
  --navy-900:#0f172a; --navy-800:#1e293b; --navy-700:#334155;
  --gold-500:#6366f1;  --gold-400:#818cf8;  --gold-100:#eef2ff;  /* "gold" is actually indigo */
  --ivory:#f8fafc; --paper:#ffffff; --ink:#0f172a; --muted:#64748b; --line:#e2e8f0;
  --shadow-sm:0 1px 2px rgba(15,23,42,.04);
  --shadow-md:0 12px 30px rgba(15,23,42,.08);
  --radius:16px;
  --serif:'Playfair Display',Georgia,serif;      /* headings h1/h2/h3 */
  --sans:'Inter','Segoe UI',…;
}
```

Shell (`MainLayout`): sticky 64px topbar with gradient `A` badge, "ARVEX / Restaurant Management",
a "Storefront" link, the user chip, and Logout. Left sidebar is a fixed 288px (`w-72`) column holding
`<NavMenu />`; content sits in a white rounded card inside `max-w-7xl`.

`NavMenu` groups by `MenuDefinition.Group` with these headings:
`MENU → "Menu & Catalog"`, `ORDERS → "Orders & Kitchen"`, `ONLINE → "Online Store"`,
`SECURITY → "Security"`, `FINANCE → "Finance"`, `ADMIN → "Administration"`.
Active item = `bg-indigo-600 text-white shadow-md`; inactive = `text-slate-600 hover:bg-slate-100`.
Icons are a per-key switch of glyphs/emoji (`◈`, `♨`, `➤`, `🛍`, `💰`, `💬`, …).

Button classes (`site.css`): `btn-blueTwo` (indigo primary), `btn-sliverOne`/`btn-grayOne`
(white secondary; note `btn-grayOne` is overridden to solid slate `#64748b`), `btn-edit` (sky `#0284c7`),
`btn-redOne` (pale red danger), `btn-brownTwo` (near-black accent).

### 10.2 Language B — customer storefront (`landing.css`, `LandingLayout`)

Talkin'-Tacos-inspired, Mercury/Geist tokens, **green on black/white**, scoped under `.tt-site`:

```css
:root {                       /* landing.css */
  --tt-brand:#06B906; --tt-brand-light:#06CF06; --tt-brand-dark:#05A205;
  --tt-bg-primary:#FFFFFF; --tt-bg-secondary:#EBEBEC; --tt-bg-tertiary:#F6F6F6;
  --tt-bg-inverse:#0D0D0D;
  --tt-text-primary:#0D0D0D; --tt-text-secondary:#4D4D4D; --tt-text-placeholder:#707070;
  --tt-text-inverse:#FFFFFF; --tt-border:#D6D6D6;
  --tt-shadow-control:0 1px 3px rgba(0,0,0,.15), 0 0 0 1px rgba(0,0,0,.10);
  --tt-shadow-nav:0 4px 12px rgba(0,0,0,.10);
  --tt-font-display:'Geist',-apple-system,…;
}
.tt-container { max-width:1312px; padding-inline:16px; }   /* 32px from md up */
.tt-section-py { padding-block:56px; }                      /* 64px from md up */
.tt-title-2xl  { 28px/35px, letter-spacing:-1px, 600 }      /* 40px/50px at 1920px+ */
.tt-btn-primary{ min-height:40px; radius:10px; green bg, near-black text }  /* -lg = 48px */
.tt-btn-secondary / .tt-btn-outline : white, 1px border, dark text
```

Component classes: `tt-hero` (full-bleed media + scrim), `tt-photo-grid`/`tt-photo-tile` (3×3 gallery),
`tt-split-band` + `tt-split-card` (image band with floating card), `tt-app-banner`/`tt-app-phone`,
`tt-carousel-track`/`tt-featured-card`/`tt-quick-add-btn`, `tt-gift-split`,
`tt-faq-list`/`tt-faq-item` (native `<details>` + chevron), `tt-loc-tabs`/`tt-loc-card`/`tt-loc-map`/`tt-loc-pin`,
`tt-nav-pill`/`tt-nav-popover`, `tt-side-drawer`/`tt-side-link`, `tt-modal-backdrop`/`tt-modal-card`,
`tt-lightbox-card`, `tt-toast`, `tt-cart-chip`/`tt-cart-count`, `tt-mobile-sticky-cta`, `tt-footer*`.

`LandingLayout` structure (top → bottom): header (`tt-header-wrap`, transparent on home, `is-solid-page`
elsewhere, `is-scrolled` added by JS after 12px of scroll) → optional floating "My Orders & Tracking"
trigger → side drawer (customers only) → mobile drawer → `<main>` (home = raw body; other pages wrapped in
`tt-store-shell` + `tt-container`) → footer (brand, links, socials, QR/app block, legal) → mobile sticky CTA →
`<CustomerChatWidget />` → modals (Careers / Team / Contact / Privacy / Terms / Accessibility).

### 10.3 Language C — transactional screens (`site.css` prefixes)

Each major screen owns a prefix so it can be restyled without collateral damage:

| Prefix | Screen |
|---|---|
| `ord-new-*`, `ord-hero*`, `ord-card*`, `ord-field`, `ord-toast`, `ord-warn` | POS `/ORD/OrderNew` |
| `ord-*`, `ord-timeline__dot`, `ord-status*` | Order Detail / boards |
| `cko-*` (`cko-layout`, `cko-card`, `cko-step-badge`, `cko-method-card`, `cko-pm-option`, `cko-summary`, `cko-tot-row`, `cko-auth-gate`, `cko-staff-panel`) | Checkout |
| `trk-*` (`trk-layout`, `trk-stepper`, `trk-step`, `trk-pill--*`, `trk-code-box`, `trk-time-row`, `trk-rider-card`, `trk-side-card`) | Track Order |
| `kb-*` (`kb-ticket`, `kb-timer--fresh/warn/hot`, `kb-type`) | Kitchen Board |
| `dvb-*` (`dvb-section`, `dvb-table`, `dvb-order`, `dvb-rider`, `dvb-badge--*`) | Delivery Board |
| `acc-*` (`acc-hero`, `acc-cash`, `acc-month*`, `acc-category`, `acc-trend`) | Finance / Reports |
| `adm-*` (`adm-avatar--c1..c5`, `adm-role`, `adm-state`) | Admin lists |
| `chat-conv*`, `cw-*` (`cw-fab`, `cw-panel`, `cw-bubble`, `cw-header`) | Chat pages / widget |
| `pay-method*`, `ec-track*`, `ob-*` | Payments, expense category track, order boards |

### 10.4 Shared components (`Shared/`)

| Component | Contract |
|---|---|
| `_DataFormTitle.razor` | `<_DataFormTitle Title="…" Subtitle="…" />` with optional `<Actions>` fragment. Renders `.data-form-title h1` |
| `_SaveCancel.razor` | `<_SaveCancel CancelUrl="@Navigator.X" IsSaving="@IsSaving" />` — standard form footer |
| `_EmptyGrid.razor` | "No records were found." placeholder |
| `LoggingErrorBoundary.razor` | wraps `@Body`; catches unhandled exceptions → logs → friendly "Try again" UI, **never** a stack trace. Keyed by `@key="Navigation.Uri"` so it resets per navigation |
| `RedirectToLogin.razor` | `<NotAuthorized>` fallback in `Routes.razor` |
| `CustomerChatWidget.razor(.cs)` | floating 💬 FAB + panel; **Customer role only**; must be rendered with `@rendermode="InteractiveServer"` |
| `AuthLayout.razor` | `<RadzenComponents @rendermode="InteractiveServer" />` + `@Body` — no chrome |
| `MainLayout` / `LandingLayout` / `NavMenu` | see §10.1 / §10.2 |

### 10.5 Standard Radzen DataGrid configuration (list screens)

```razor
<RadzenDataGrid Data="@Rows" TItem="XxxListDTO"
                AllowFiltering="true" AllowSorting="true" AllowPaging="true"
                PageSize="20" FilterMode="FilterMode.SimpleWithMenu"
                PagerHorizontalAlign="HorizontalAlign.Left"
                ShowPagingSummary="true" class="rz-shadow-2">
```

Storefront-facing grids use `class="rz-datagrid-premium"` instead, for the softer staff styling.
`RZ` premium skin is defined in `site.css` (uppercase 11px headers, `#f8fafc` thead, hover rows).

### 10.6 Status → colour semantics (keep these consistent)

| Status | Pill | Tailwind/text |
|---|---|---|
| `Pending` | amber | `bg-amber-100 text-amber-800` |
| `Confirmed` | blue | `bg-blue-100 text-blue-800` |
| `Preparing` | cyan | `bg-cyan-100 text-cyan-800` |
| `Ready` | emerald/green | `bg-emerald-100 text-emerald-800` |
| `OutForDelivery` | violet | `bg-violet-100 text-violet-800` |
| `Delivered` | green | `bg-green-100 text-green-800` |
| `Completed` | slate | `bg-slate-100 text-slate-700` |
| `Cancelled` | red | `bg-red-100 text-red-700` |

Payment: `Paid` green, `Partial` yellow/amber, `Unpaid` red, `Refunded` slate.
Order type: **Self Pickup = amber**, **Delivery = blue**, **Dine-in = slate** (used in `cko-*`, `trk-*`,
`CUSMyOrders`, `kb-type-*`).

### 10.7 Print

`/ORD/Invoice` uses `AuthLayout`, `.invoice-sheet`, `.invoice-header/.invoice-meta/.invoice-items/
.invoice-totals/.invoice-grand-total/.invoice-footer`, and `.invoice-toolbar.no-print` +
`.no-print` so the toolbar disappears when printing. `PrintAsync` in `ORDInvoice.razor.cs` triggers the
browser print dialog via JS.

---

## 11. E-commerce storefront UI patterns (deep dive)

This is the part most likely to be extended, so it is documented screen by screen.

### 11.1 Landing page `/` (`Index.razor`, 10 sections)

1. **`tt-hero`** — full-bleed image (`HeroImage`), scrim, eyebrow headline, single primary CTA
   "Order online" → `/CUS/Menu`.
2. **Brand intro + 3×3 food gallery** (`tt-photo-grid` of `FoodGallery`) — each tile is a `<button>` that
   opens `tt-lightbox-card`.
3. **Catering & Events** — `tt-split-band` (background image) + `tt-split-card` (card image + copy + CTA
   opening the "Catering" inquiry modal).
4. **App promo banner** — copy + two store badges (both open the "App" modal) + phone mockup.
5. **Food Truck** — same split-card pattern, CTA opens "FoodTruck" modal.
6. **Locations headline + 3×3 dining gallery** (`LocationGallery`, same lightbox).
7. **Featured carousel** — `tt-carousel-track` of `tt-featured-card`, each with a `+` quick-add button,
   plus ‹ › buttons that call `ttScrollContainer('tt-featured-track', ±320)`.
8. **Gift cards** — `tt-gift-split` copy + photo, CTA opens the "GiftCard" modal ($25/$50/$100/$150).
9. **FAQ** — native `<details>` list, chevron rotates via CSS.
10. **Our locations** — tab rail (`tt-loc-tabs`, scrollable) + `tt-loc-card` with a map image linking to
    Google Maps, address/contact block, and a "See hours / See info" toggle showing the weekly table
    (today's row highlighted `.is-today`).

Modals: `tt-modal-backdrop` + `tt-modal-card`, closed by clicking the backdrop or the Close button
(`@onclick:stopPropagation` on the card). Toast: `tt-toast` with a "Checkout ›" link, auto-clears after ~3.2 s.

**Content sources:** images come from the DB (`ADM_ProjectDocuments` by `DocumentType`, ordered by
`DisplayOrder`) and fall back to static files or Unsplash URLs when a slot is empty. Locations, FAQ copy,
team and careers text are **hard-coded in `Index.razor.cs`** (`Locations`, `FaqItems` records) — they are
presentational, not data-driven.

**Quick add:** `QuickAddFeaturedAsync` re-checks the serving window, then `Cart.AddProduct(product, 1, null, 0m)`
and shows a toast. If the featured tile has no linked product (fallback tile), it navigates to `/CUS/Menu`.

### 11.2 Menu `/CUS/Menu` (`CUSMenu.razor`)

Structure: `rms-hero` (eyebrow, big title, three badges, and — when the cart is non-empty — a
`rms-hero-cta` checkout pill showing count + total) → sticky `rms-cat-bar` (‹ rail › of `rms-cat-chip`
buttons, plus a combo chip with `id="-1"`) → one `rms-cat-section` per category → optional
"Set Menus / Combos" section → fixed `rms-cart-bar` at the bottom → `rms-toast`.

Product card (`rms-card`):
- `rms-card-media` with DB image (`/api/product-image/{id}`) or deterministic Unsplash fallback
  (`s_MenuImages[abs(id) % 6]`), `onerror` fallback, `loading="lazy"`
- optional `rms-card-window` badge showing the serving window (`◷ 7:00 AM – 11:00 AM`)
- `rms-card-name` + `rms-card-price`
- `rms-avail.ok` / `rms-avail.off` availability line (only when a window exists)
- `rms-size-select` when `HasSize` (options show `SizeName (+৳/currency delta)`)
- `rms-add-btn` — disabled and labelled "Not available" outside the window
- whole card gets `.is-unavailable` when outside the window

Combo card (`rms-combo-card`): glow layer, image, `rms-combo-badge` "Chef's combo", item list
(`rms-combo-items` → "Burger × 2"), price + "Add combo" button.

Behaviour:
- **Progressive disclosure**: 6 cards per section, `rms-show-more` reveals +6 and shows
  "N more" remaining.
- **Scroll spy**: `wwwroot/js/site.js` → `rmsMenuScrollSpy` observes `[id^="cat-"]` sections
  (IntersectionObserver + throttled scroll + `scrollend`), calls back into Blazor via
  `[JSInvokable] SetActiveCategoryFromScroll(categoryId)`, which re-highlights the chip and asks
  `rmsCenterCategoryChip()` to centre it in the rail. Clicking a chip calls
  `rmsMenuScrollSpy.scrollTo(id)` which **suspends** the spy during the smooth scroll (a Blazor
  re-render mid-animation makes Chrome cancel it).
- Accent colour per category: `s_CategoryAccents[abs(categoryId) % 6]` → CSS var `--rms-accent`.
- Empty category → `rms-empty` "New dishes are coming to this category soon."
- Cart bar shows item count + total; "My Orders" ghost button only when authenticated.

### 11.3 Cart (`Models/CustomerCart.cs`, scoped service)

```csharp
List<CartLine> Lines;  int ItemCount;  decimal Total;  bool IsHydrated;
event Action? OnChange;
void Hydrate(IEnumerable<CartLine>? stored);
void AddProduct(MNU_ProductListDTO p, int qty, int? sizeId, decimal sizeExtra);
void AddSetMenu(MNU_SetMenuListDTO s, int qty);
void ChangeQuantity(CartLine line, int qty);   // min 1
void Remove(CartLine line);
void Clear();
```

- `CartLine`: `ProductId`, `SetMenuId`, `Name`, `UnitPrice` (**already includes the size delta**),
  `Quantity`, `SelectedSizeId`, `LineTotal`.
- Merge rule: same `ProductId + SetMenuId + SelectedSizeId` → quantities add up; a different size is a
  **separate line**.
- Scope: one cart per Blazor circuit.
- **Persistence:** `LandingLayout` serialises `Cart.Lines` to `localStorage["arvex_customer_cart_v1"]`
  on every `OnChange` (`ttCartStorage.save`) and hydrates once on first render (`ttCartStorage.load` →
  `Cart.Hydrate`). `Hydrate` runs only once (`IsHydrated`) so a reload cannot double the basket.
- **Not supported yet:** add-ons, kitchen notes, per-line discounts (all exist on `ORD_OrderItem` but the
  cart has no UI for them).

### 11.4 Checkout `/CUS/Checkout` (`CUSCheckout.razor` + `.razor.cs`)

Layout: `cko-layout` = left column (cards) + right sticky `cko-summary`.

Empty cart → centred `🛒` empty state with "Browse Menu".

**Left column**

1. **`cko-card` "Your Items"** — `cko-cart-table` (Item / Qty / Price / Total / remove) with
   `cko-qty-ctrl` (− count +) and `cko-remove-btn`. Footer link "+ Add more items".
2. **Sign-in gate** (`cko-auth-gate`) when anonymous — "Your cart is saved" + Sign in / Create account,
   both carrying `?returnUrl=/CUS/Checkout`.
3. **Step 2 — "How do you want it?"** — two `cko-method-card` buttons:
   🛵 Home Delivery ("Pay now or cash on delivery") and 🏃 Self Pickup ("Full prepayment required").
   Selected card gets `cko-method-card--active` + `cko-method-check` ✓. A `cko-policy-notice`
   (blue for delivery, amber for pickup) restates the policy including the 8-hour hold.
4. **Step 3 — Contact / Delivery details** — `cko-fields-grid`: Phone (required), Address (required,
   full-width, delivery only), Landmark (optional, delivery only). Values pre-filled from
   `CUS_CustomerProfile`.
5. **Step 4 (pickup only) — Pickup Time** — hint line quoting the earliest slot and the hold window,
   `<InputDate Type=DateTimeLocal>` with `min = EarliestPickupAt(now)` and
   `max = now + 7 days`, plus a three-node `cko-timeline-strip`
   ("Order placed / Kitchen prepares ~30 min / Food ready → collect by +8 hrs").
6. **Payment** (step 4 or 5 depending on mode):
   - pickup → `cko-pm-option` radio pair: 💳 Card/Online, 📱 bKash/Nagad; **no cash**; a notice says cash
     on pickup is unavailable; an "amount to pay now" row; and for customers a mandatory
     `cko-ack-label` checkbox ("I understand that payment of X is required … held for 8 hours") which
     gates the submit button.
   - delivery → `cko-pm-option` pair: 💵 Cash on Delivery, 💳 Pay Online.
   - **staff panel** (`cko-staff-panel`, only when Admin/Manager/Cashier): Tax %, Discount (max shown),
     Cash received.
7. **Special instructions** — single `cko-input`.
8. **`cko-error-box`** and **`cko-submit-row`** — `cko-place-btn` labelled "Place Pickup Order" /
   "Place Delivery Order" (disabled while saving, or while pickup is unacknowledged).

**Right column (`cko-summary`)** — method badge (`badge-amber` pickup / `badge-blue` delivery), mini item
list, totals (`Subtotal`, `Discount` in green with a leading −, `Tax (x%)`, **Total Payable**), staff-only
cash lines (`Cash received`, `Change` green, `Due` red), the 8-hour hold notice, and a
"🔒 Secure checkout" note.

**Totals maths (page-side, mirrored server-side in `CreateOrder`):**

```csharp
SubTotal          = Cart.Total
MaxDiscountAmount = 0 (customer) | SubTotal×10% (cashier) | SubTotal (admin/manager)
EffectiveDiscount = Clamp(DiscountAmount, 0, MaxDiscountAmount)
TaxAmount         = (SubTotal − EffectiveDiscount) × TaxPercent/100
TotalAmount       = SubTotal − EffectiveDiscount + TaxAmount
ChangeAmount      = Max(0, CashReceived − TotalAmount)
DueAmount         = Max(0, TotalAmount − CashReceived)
```

**`PlaceOrderAsync` order of operations**

1. not authenticated → navigate to login with `returnUrl`
2. validate: cart not empty; phone required; address required when delivery; pickup slot within
   `[now+30min, now+7d]`; staff cash must cover the total for pickup; customer must pick a method and tick
   the acknowledgement; tax `0–100`; discount `0..MaxDiscount`; cash `>= 0`
3. upsert `CUS_CustomerProfile`
4. build `ORD_Order`: `OrderType = IsPickup ? Parcel : Delivery`, `PlacedOnline = true`,
   `PrepaymentRequired = IsPickup`, `PickupTime` (pickup only), `DeliveryAddress/Phone/Landmark`
   (delivery only)
5. `CreateOrder(..., discountAmount, taxRate)` — customer always 0 discount and 5% tax
6. payment:
   - staff cash > 0 → `RecordPayment(min(cash, total), Cash)`
   - pickup (customer) → `RecordPayment(total, Online, "{method}-prepaid")`
   - delivery + "Pay Online" → `RecordPayment(total, Online, "delivery-prepaid")`
   - delivery + COD → **no payment row** (stays `Unpaid` until the rider/counter collects)
7. `KitchenHub` broadcast `NewOrderAlert` with the order number and a pickup/delivery message
8. `Cart.Clear()` → navigate to `/CUS/TrackOrder?id={orderId}`

### 11.5 Track Order `/CUS/TrackOrder` (`LivePageBase`, 10 s refresh)

- Header: eyebrow "Live Order Tracking", order number, "Auto-refreshes every 10 seconds", and a
  "Switch:" `<select>` of the customer's recent orders when there is more than one.
- No order → `tt-surface-muted` empty state with "Order Online" / "My Orders".
- `trk-card` **status row**: status pill (`trk-pill--*` + emoji), type badge (amber pickup / blue delivery),
  total.
- `trk-stepper` — step list differs by mode:
  delivery `Pending→Confirmed→Preparing→Ready→OutForDelivery→Delivered→Completed`,
  pickup `Pending→Confirmed→Preparing→Ready→Completed`.
  `StepReached` = `(int)current >= (int)step`; cancelled reaches nothing.
  Labels: Received / Confirmed / Preparing / Ready / On the way / Delivered / Done.
- **Pickup card**: giant `trk-code-box` with the 6-char pickup code ("Show this code when collecting"),
  requested pickup time, "Food ready since", and a live countdown row that turns
  `trk-time-row--urgent` and then `--expired` ("Hold window EXPIRED") with
  `(Xh Ym remaining)`. Before Ready it shows the "hold window starts once marked Ready" note.
- **Delivery card**: address + landmark + phone, and — when a rider is assigned — `trk-rider-card`
  (🚴 avatar, name, vehicle, "On the way"/"Busy") with a 📍 **Live map** link to
  `openstreetmap.org/?mlat=…&mlon=…` built from the rider's stored coordinates.
- **Items** table, **Status History** timeline (newest first, `From → To (reason)` + timestamp).
- Side panel: dark `trk-side-card--dark` (Payment, Placed, Total), "Need help? → Chat Support"
  (hidden once Delivered/Completed/Cancelled), then actions: **Print Invoice**,
  **Cancel Order** (only while `Pending`; otherwise a note explaining cancellation is no longer possible),
  **← My Orders**.

### 11.6 My Orders `/CUS/MyOrders`

Header + "+ New Order" CTA, success banner, then a premium Radzen grid: Order #, Placed, Type pill
(🏃 Self Pickup / 🛵 Delivery / 🍽 other), Status pill, Payment pill, Total, and Actions
(**Track** always; **Cancel** only when `Pending`). `EmptyTemplate` invites the customer to order.

### 11.7 Support chat `/CHT/Chat` + floating widget

- `/CHT/Chat` is the full-page customer chat (Landing layout, `Customer` role only).
- `CustomerChatWidget` is the always-available floating 💬 FAB (`cw-fab`) rendered by `LandingLayout` for
  customers only. Opening it lazily creates/loads the conversation, marks customer messages read, and
  subscribes to `ReceiveStaffReply` / `MessagesRead`. Closed + new reply → unread badge increments.
  Enter sends, Shift+Enter newlines. `window.rmsOpenSupportChat()` opens the FAB from the nav menu.
- Staff side is `/CHT/StaffChat` (conversation list + thread, `chat-conv*` classes) — it joins the
  `staff` group and can read/reply to any customer.

### 11.8 Storefront UX rules worth preserving

- **Guest browsing, authenticated buying.** Menu and checkout render anonymously; checkout shows the cart
  plus a sign-in gate, and the cart survives the login round-trip (localStorage + `returnUrl`).
- **Never dead-end the customer.** Every empty state offers the next action (browse menu / my orders /
  chat support).
- **Money is always re-derived server-side.** The client totals are display only.
- **Availability is respected everywhere** — menu card, POS, and the manager.
- **Pickup is prepaid, and the UI says so three times**: on the method card, in the amber policy notice,
  and in the acknowledgement checkbox that gates the submit button.

---

## 12. Staff back-office UI patterns

### 12.1 List page (the dominant pattern)

Two files: `XxxList.razor` (markup) + `XxxList.razor.cs` (code-behind partial class).

```razor
@page "/MENU/ProductList"
@attribute [Authorize]
@inherits SecurityPage

<_DataFormTitle Title="Product List" />
<a class="btn btn-blueTwo btn-sm mb-3" href="@Navigator.ProductEdit">New Product</a>
<RadzenDataGrid … />   @* §10.5 *@
```

```csharp
public partial class MNUProductList(IMNUCatalog catalog, IDbLogger logger) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;
    public IList<MNU_ProductListDTO> ProductList { get; set; } = new List<MNU_ProductListDTO>();

    protected override async Task OnInitializedAsync()
    {
        try { await LoadAsync(); }
        catch (Exception ex) { m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath); throw; }
    }
    private async Task LoadAsync() => ProductList = await Task.Run(() => m_Catalog.GetAllProducts());
}
```

### 12.2 Edit page

`[SupplyParameterFromQuery(Name = "id")] public int Id` → `IsEdit => Id > 0`. New records are seeded with
`IsActive = true`, `RecordedBy = await CurrentUserNameAsync()`, `RecordedOn = DateTime.Now`.
`SaveAsync` sets `IsSaving`, validates manually, sets `RecordedBy` again, calls create/update inside
`Task.Run`, then `navigation.NavigateTo(Navigator.XxxList)`. Errors → `ErrorMessage` string rendered in an
`alert alert-danger`. Forms use `<EditForm Model="@Model" OnValidSubmit="SaveAsync">` with a
Bootstrap `row` / `col-sm-2 col-form-label` / `col-sm-6` grid and `<_SaveCancel … />` at the bottom.

Image fields: `<InputFile>` + `IBrowserFile` (5 MB cap), preview via
`data:{contentType};base64,…`, and a "Remove image" path that nulls `ImageData`/`ImageContentType`.

### 12.3 POS `/ORD/OrderNew`

`ord-hero` (order-type chip, "New Order", live clock, item/line counters, Total + Payment badges) →
optional `ord-toast` (success) / `ord-warn` (error) → two-column `ord-grid`:

- Left: **Step 1 Fulfilment** (`ord-new-type` cards for Dine-in / Self Pickup / Home Delivery, each with
  icon, label, hint and ✓), then conditional fields — table select for dine-in, customer email + phone +
  address + landmark for delivery.
- Line editor: `POSLine` rows (product, size, qty ±, kitchen note, remove) + "Add line".
- **Discount** dropdown → `CalculateDiscount(id, SubTotal, role, "pos")` recomputes `DiscountAmount`.
- **Payment**: method chips (Cash / Card / Online), "collect payment" toggle, tendered amount + "exact cash"
  shortcut, change display.
- Right: live summary (subtotal, discount, tax 5%, total) and **Place order**.

`PlaceOrderAsync`: blocks when every line is empty, blocks unavailable products (listing their names),
requires a table for dine-in, resolves the delivery customer **by registered email or username**
(`FindByEmailAsync` → `FindByNameAsync`) and refuses unknown ones, blocks cash tendered below total, then
creates the order, records payment (failure is logged but the order still stands — "Order placed, but the
payment could not be recorded"), broadcasts `NewOrderAlert`, and navigates to the order detail.

### 12.4 Order boards (`ORDOrderBoard`, shared by `/ORD/OrderList` and `/ORD/CounterOrders`)

One component, `[Parameter] bool IsOnline`, splitting rows by `IsOnlineOrder` (= `PlacedOnline`).
KPI strip: Total / Active / Done / Cancelled / Today / Total value. Filter chips
(All / Active / Done / Cancelled) + free-text search over number, customer, phone, table.
Each row offers the next status action (`NextStatusFor`) and Cancel; `IsBusy` guards double-clicks.

### 12.5 Kitchen Board `/ORD/KitchenBoard` (`LivePageBase`)

Only tickets in `Pending / Confirmed / Preparing / Ready`. Filter chips (All / New / Cooking / Ready),
search across number, table, customer, phone, item names. FIFO ordering by `RecordedOn`.
KPI: queue, cooking, ready counts + "longest wait".
`kb-ticket` shows type icon/label, order number, table or customer, elapsed timer
(`kb-timer--fresh ≤10 min`, `--warn ≤20`, `--hot` beyond), item list with quantity, size and
`+ addons` tags, kitchen notes, and one big action button (`Accept order` / `Start cooking` / `Mark ready`).
Refresh is polling, not push.

### 12.6 Delivery Board `/DLV/DeliveryBoard` (`LivePageBase`)

Sections (`dvb-section`):
1. **Riders** (`dvb-rider`) — name, vehicle, availability dot, active load, idle count, and a
   "show unavailable riders" toggle (unavailable riders stay visible, greyed, so the dispatcher can see
   who is on break).
2. **Ready for delivery** — assignable orders with a rider dropdown (`RidersFor(order)` excludes the
   currently assigned rider) and an Assign button; shows `DLV_Dispatch.WaitingReason` context.
3. **Awaiting dispatch** — still in the kitchen, visible but not assignable.
4. **Active deliveries** (`dvb-table`) — rider, status select (`AllowedStatusChanges`), reassign dropdown,
   Unassign ("returned to the dispatch pool"), and a right-edge fade (`dvb-has-overflow`) managed by
   `rmsDispatchOverflow` JS so a scrolled-off column never looks clipped.

Selections are pruned on every refresh so a stale order/rider id can never be submitted.

### 12.7 Finance

`/ACC/Finance` — `acc-hero` with month navigation (‹ Today ›), cash-in-hand block (opening cash, in/out,
"set your opening cash" warning when zero), three "today" mini cards, then profit/margin, category mix,
daily trend, 6-month comparison, recent expenses, and quick actions to add Purchase / Daily / Monthly.
`/ACC/ExpenseList` — filter by kind + date range + search, grid with `KindLabel` and `QuantityLabel`.
`/ACC/ExpenseEdit` — kind-driven category dropdown (`ACC_Catalog.Categories(kind)`), item/vendor
autocomplete from history, `Quantity × UnitPrice` → "use calculated amount" shortcut.
`/ACC/MonthlyReport` — monthly bills table + "copy previous month's bills" action + per-month profit list.

### 12.8 Admin

- `/ADM/UserList` — KPI chips (total/active/locked/staff/customers), filters, search, `adm-avatar--c1..c5`
  colour derived from the name's char sum, `adm-role` chips per role, lock/unlock toggle
  (`LockoutEnd = DateTimeOffset.MaxValue`), and an inline "create account" form (name, email, password, role).
- `/ADM/UserMenuAccess` — pick a user, toggle every menu key, Save (wipe + reinsert) or Reset (delete rows →
  back to role defaults). Admin/Manager always keep `ADM.UserMenuAccess`.
- `/ADM/AuditLogList`, `/ADM/ErrorLogList` — recent rows, delete one / clear all.
- `/ADM/DocumentList` — upload images into the 8 `DocumentType` slots, set title + display order,
  activate/deactivate. 5 MB cap, image content types only.

---

## 13. Real-time & refresh model

| Mechanism | Where | Notes |
|---|---|---|
| `LivePageBase` | Kitchen Board, Delivery Board, Track Order | `PeriodicTimer(10 s)` started on first render, `SemaphoreSlim(1,1)` prevents overlapping refreshes, `CancellationTokenSource` cancelled in `DisposeAsync` |
| `KitchenHub` | POS + checkout publish, nobody subscribes | `NewOrderAlert` to all clients (the board polls instead) |
| `ChatHub` | chat pages + `CustomerChatWidget` | groups `staff`, `customer_{userId}`; see §7.9 |
| `Navigation.LocationChanged` | `NavMenu`, `MainLayout`, `LandingLayout` | re-resolve menus/permissions and re-render |

**Threading rules for pages:** every DB call is wrapped in `Task.Run(...)` so the Blazor circuit thread is
never blocked; sequential awaits only (parallel `Task.Run` calls would share the scoped context and throw);
`StateHasChanged()` is invoked via `InvokeAsync` from timers/events.

---

## 14. Media & images

- Product, set-menu and landing images are `byte[]` **in the database** — no file system, no blob storage.
  This is a deliberate deployment-simplicity decision.
- Upload: `IBrowserFile` → `OpenReadStream(5 * 1024 * 1024)` → `byte[]` + `ContentType`.
- Serve: `/api/product-image/{id}`, `/api/setmenu-image/{id}`, `/api/document-image/{id}` —
  `Results.File(bytes, contentType ?? "image/jpeg")`, `404` when empty.
- Storefront fallback chain: DB image → static file (`/images/landing/*.jpg`) → Unsplash URL →
  `onerror` swap to `/images/landing/gift-cards.jpg`.
- Deterministic placeholder pickers exist so a missing image is still stable per id:
  `s_MenuImages[abs(id) % 6]` (products), `s_MenuImages[abs(id + 3) % 6]` (combos).

---

## 15. Configuration, seed & database lifecycle

`appsettings.json` keys:

```json
{
  "ConnectionStrings": { "DefaultConnection": "Server=…\\SQLEXPRESS;Database=RestaurantManagement;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True" },
  "Jwt": { "Issuer": "RestaurantRMS", "Audience": "RestaurantRMSClient", "Key": "REPLACE_WITH_A_LONG_RANDOM_SECRET_KEY_12345" },
  "Serilog": { "MinimumLevel": { "Default": "Information", "Override": { "Microsoft": "Warning" } } },
  "AllowedHosts": "*"
}
```

Environment overrides: `ConnectionStrings__DefaultConnection`, `SeedAdmin__Email`, `SeedAdmin__Password`,
`Jwt__Key`.

`DbInitializer.SeedAsync` runs on **every** startup, in order:

1. `PrepareDatabaseAsync` — if there are pending migrations: when the schema already exists but
   `__EFMigrationsHistory` is empty, **baseline** the pending migrations (insert history rows) instead of
   re-creating tables; otherwise `MigrateAsync()`.
2. `EnsureAppSchemaAsync` — idempotent raw SQL that adds post-hoc columns
   (`MNU_Products.AvailableFrom/AvailableTo`, `ORD_Orders.PickupTime/PickupCode/DeliveryAddress/
   DeliveryPhone/DeliveryLandmark/ReadyAt/PickupDeadline/PrepaymentRequired/PlacedOnline`) and creates
   `ACC_Expenses` / `ACC_CashSettings` if missing. Every statement is guarded with
   `IF COL_LENGTH … IS NULL` / `IF OBJECT_ID … IS NULL`.
3. `SeedRolesAsync` — the five roles.
4. `SeedAdminAsync` — creates the admin if absent, assigns `Admin`, warns if the default password is used.
5. `SeedMenuAsync` — one "Beverages" category + one "Classic Coffee" product **only if the catalog is empty**.

Migrations live in `Restaurant.DataAccess/Migrations`. Commands:

```powershell
dotnet ef database update --project Restaurant.DataAccess --startup-project Restaurant.Web
dotnet ef migrations add MyChange  --project Restaurant.DataAccess --startup-project Restaurant.Web
```

Stored procedures: run `Restaurant.DataAccess/Misc/StoredProcedures.sql` manually in SSMS after migrating.
Other SQL helpers: `Misc/Seed Data.sql`, `Misc/Configuration.sql`, `Misc/DeleteData.sql`,
`docs/UserManual/MasterData_Sample.sql`.

---

## 16. Testing

`Restaurant.Tests` — xUnit + Moq + FluentAssertions. Run with `dotnet test Restaurant.slnx`.

| File | Covers |
|---|---|
| `CartTests` | merge-by-product-and-size, separate line per size, quantity floor of 1, totals |
| `DispatchTests` | `DLV_Dispatch.CanBeAssigned` across every status/type combination |
| `InvoiceTests` | `InvoiceModel` paid/due/change and `PAID/PARTIAL/UNPAID` labels |
| `OrderDetailTests` | `ORD_Fulfillment.ParseAddonIds` (JSON array, legacy CSV, blanks, junk) + balance arithmetic |
| `ValidatorTests` | `ProductEditValidator`, `OrderNewValidator` rules |

The suite targets the **pure** domain classes on purpose — there is no integration/DB test project, so any
change to pricing, status rules or fulfilment constants should be covered by adding to these files.

---

## 17. Conventions (do / don't) and extension recipes

### 17.1 Naming & style

- Private fields: `m_CamelCase` (`m_Catalog`, `m_Log`, `m_Cart`).
- Managers: one per module, `#region ModuleName` inside, `try { … } catch { Debug.WriteLine(ex.ToString()); throw; }`.
- Page code-behind: primary constructor injecting interfaces, stored into `m_` fields.
- Every page inherits `SecurityPage` (or `LivePageBase`).
- URLs only via `Navigator.*`; menu keys only via `AppMenus.*` constants.
- Route/menu/alias trio must be kept in sync when adding a page.

### 17.2 Do / Don't

| Do | Don't |
|---|---|
| `using var db = NewContext();` per manager method | inject a scoped `DbContext` into a manager |
| `AsNoTracking()` on reads | track entities you never update |
| `Task.Run(...)` around DB calls in pages | call a manager synchronously on the circuit thread |
| throw after logging in managers | swallow exceptions |
| re-check price/availability/discount server-side | trust client-sent totals |
| soft delete (`IsActive = false`) | hard delete business rows |
| `decimal` for money | `double`/`float` |
| write a status-history row with every status change | mutate `OrderStatus` silently |
| `@rendermode="InteractiveServer"` only where interactivity is needed | make every page interactive |

### 17.3 Adding a new module (e.g. `RPT_`)

1. `Restaurant.Domain/RPT/RPT_*.cs` — entities implementing `IRecordedEntity` + list DTOs.
2. New enums → `Restaurant.Domain/Global.cs` (or a module-local file like `ACC_Expense.cs` does).
3. `RestaurantDbConModel` — add `DbSet<>` + relations/indexes in `OnModelCreating`.
4. `Restaurant.DataAccess/Ifaces/RPT/IRPT….cs`.
5. `Restaurant.DataAccess/Managers/RPT/RPT…Manager.cs : BaseDataManager`.
6. `DependencyInjection.cs` — `services.AddScoped<IRPT…, RPT…Manager>();`.
7. Migration + `dotnet ef database update`.
8. `Navigator.cs` — route constants.
9. `AppMenus.cs` — key constant + `MenuDefinition` (group, label, path, default roles, aliases).
10. `NavMenu.razor` — add the icon case in `MenuIcon`.
11. `Pages/RPT/RPTXxxList.razor` + `.razor.cs`, `RPTXxxEdit.razor` + `.razor.cs`.
12. If the module needs its own visual language, add a prefixed block to `site.css` — never restyle
    `tt-*` (storefront) or another module's prefix.

---

## 18. Known gaps, inconsistencies & traps

Read this before "fixing" something that looks wrong — some of it is intentional, some is debt.

1. **FluentValidation is registered but not wired into forms.** `IValidator<MNU_Product>` and
   `IValidator<ORD_Order>` are in DI and unit-tested, but `EditForm` has no validator component, so pages
   do manual `if (string.IsNullOrWhiteSpace(...))` checks. Adding `<FluentValidationValidator />` would
   change behaviour — verify each form first.
2. **`ORD_Order.CreatedByUserId` stores a username, not a user id.** The property name is misleading.
3. **`PAY_Discount.Scope` is decorative.** Discounts always apply to the whole order;
   `CalculateDiscount` ignores `Scope`.
4. **Add-ons are dormant.** `MNU_Addon`, `ORD_OrderItem.SelectedAddonsJson` and the
   `+ addons` display on Kitchen/Order Detail all exist, but **nothing writes `SelectedAddonsJson`** —
   the cart and POS have no add-on picker, and `CartLine` has no add-on field.
5. **`GetAllDeliveryMen` (stored procedure) returns no `ActiveOrderCount` and no coordinates**, so the
   Delivery Man list page and the order-detail rider dropdown show load 0 and no position. Only
   `GetDeliveryMenWithLoad()` (EF) is complete — that is what the Delivery Board uses.
6. **`ORD_Table.IsOccupied` is never updated.** Dine-in tables are never marked occupied/free.
7. **Order numbers are not race-proof.** `GetNextOrderNumber` = `MAX(RIGHT(OrderNumber,4)) + 1` with no
   lock; two simultaneous orders can theoretically collide (the unique index would then throw).
8. **Currency formatting depends on server culture.** Everywhere uses `ToString("C")` (usually `$` on a
   US/en machine) and the finance page prefixes a literal `$`. There is no BDT/`৳` culture configured —
   set `CultureInfo` explicitly if the client wants taka.
9. **Tax is a magic 5% in three places**: `ORDOrderManager.TaxRate`, `ORDOrderNew.TaxAmount`, and
   `CUSCheckout.TaxPercent` default. The invoice footer label is hard-coded `"Tax (5%)"`. Changing the
   rate requires touching all four.
10. **Discount allocation can over-allocate to the last line** (`ReferenceEquals(item, items.Last())`
    takes the whole `remaining` without clamping to that line's gross). Fine for normal discounts, but a
    line-level receipt could show a discount larger than the line.
11. **`TrackOrder` cancels via `UpdateOrderStatus`**, not `CancelMyOrder`, so it skips the manager's
    "only Pending" guard — the UI hides the button, but the code path is looser than `/CUS/MyOrders`.
12. **Order detail / invoice / tracking show `Product #{id}` / `Set Menu #{id}`** for line items in some
    places (`ORDInvoice`, `CUSTrackOrder` items table), because they read `ORD_OrderItem` directly without
    the `GetOrder` name resolution. `ORDOrderDetail` and `KitchenBoard` do resolve names.
13. **`ORD_OrderDetail` allows any status via dropdown** (only the prepaid-pickup confirm is blocked) —
    it can skip kitchen steps. The boards are the safe path.
14. **Delivery Board's status select is not validated against the current status** beyond the
    `AllowedStatusChanges` list; a dispatcher can mark `Delivered` straight from `Preparing`.
15. **`PROJECT.md` is stale** (no `ACC_`, no dispatch/fulfilment rule classes, no counter order board,
    no pickup hold). This file supersedes it.
16. **Landing content is hard-coded** (locations, hours, FAQ, team, careers). Only images are DB-driven.
17. **`MNU_Product.ImageUrl` / `MNU_Category.ImageUrl` are unused** — images are `ImageData` + endpoint.
18. **`PaymentStatus.Refunded` is never set**; there is no refund flow.
19. **`ACC_` tables are created by raw SQL**, not EF migrations (guarded, idempotent). A future migration
    must not duplicate them.
20. **`ORD_Order.StatusHistories` is not ordered by the DB** — pages sort explicitly
    (`OrderByDescending(x => x.ChangedAt)`). Keep doing that.

---

## 19. Recipes for common changes

**"Change the tax rate"** → `ORDOrderManager.TaxRate`, `ORDOrderNew.TaxAmount` (hard-coded `0.05m`),
`CUSCheckout.TaxPercent` default, `ORDInvoice` label. Consider a config key instead of a constant.

**"Add a third online fulfilment mode"** → `OrderType` enum + `ORD_Fulfillment` labels/icons/policy +
`CreateOrder` guards + `CUSCheckout` method cards + `CUSTrackOrder` step arrays + `DLV_Dispatch` +
`AppMenus`/`Navigator` if it needs a new page. Then update §7.3/§7.4 here.

**"Let customers add add-ons"** → `CartLine.AddonIds`, cart UI on `rms-card`, serialize into
`ORD_OrderItem.SelectedAddonsJson`, include add-on price in `UnitPrice` **and** re-verify it in
`CreateOrder` (which currently ignores add-ons entirely).

**"Show real item names on the invoice"** → use `ORDOrderManager.GetOrder(id)` (which fills `ItemName`)
instead of reading `ORD_Order.Items` directly in `ORDInvoice.razor.cs` / `CUSTrackOrder`.

**"Add a report"** → new `RPT_` module (§17.3); read from `ORD_Orders` (exclude `Cancelled`, `IsActive`)
+ `ACC_Expenses`, mirroring `ACCAccountsManager.GetSummary` aggregation style.

**"Restyle the storefront"** → only `landing.css` + `tt-*`/`rms-*` markup. Never touch `site.css`.

**"Add a menu item"** → `AppMenus` constant + entry + `NavMenu.MenuIcon` case + `Navigator` constant +
page + alias in the parent menu definition.

---

## 20. Quick file index

```
Restaurant.Common/       AppConstants.cs  AppMenus.cs  DbLogger.cs  IDbLogger.cs  TimeZoneUtility.cs

Restaurant.Domain/       Global.cs (IRecordedEntity + enums)
  MENU/                  MNU_Catalog.cs (entities+DTOs)   MNU_Availability.cs (serving window)
  ORD/                   ORD_Order.cs (entities+DTOs)     ORD_Fulfillment.cs (pickup policy)
  PAY/                   PAY_Finance.cs
  DLV/                   DLV_DeliveryMan.cs               DLV_Dispatch.cs (assignment rules)
  CUS/                   CUS_CustomerProfile.cs
  ACC/                   ACC_Expense.cs (entities + reporting DTOs + ACC_Catalog)
  ADM/                   ADM_AuditLog.cs  ADM_ErrorLog.cs  ADM_UserMenuPermission.cs  ADM_ProjectDocument.cs
  CHT/                   CHT_Chat.cs

Restaurant.DataAccess/   DbModel/RestaurantDbConModel.cs  DbModel/ApplicationUser.cs
                         Managers/Common/BaseDataManager.cs
                         Managers/{MENU,ORD,PAY,DLV,CUS,ACC,ADM,CHT}/*Manager.cs
                         Ifaces/{…}/*.cs   DependencyInjection/DependencyInjection.cs
                         Mapping/MappingProfile.cs   Misc/StoredProcedures.sql   Migrations/

Restaurant.Web/          Program.cs  App.razor  Routes.razor  appsettings.json  _Imports.razor
  Auth/                  AuthEndpoints.cs  DbInitializer.cs  JwtTokenService.cs
                         ProductImageEndpoint.cs  DocumentImageEndpoint.cs
  Data/                  DbLogger.cs (DB error log)
  Hubs/                  KitchenHub.cs  ChatHub.cs
  Models/                CustomerCart.cs  POSLine.cs  InvoiceModel.cs
  Pages/                 Navigator.cs  SecurityPage.cs  LivePageBase.cs  Dashboard.razor
  Pages/{MENU,ORD,PAY,ACC,DLV,ADM,CHT,CUS,Security}/…
  Services/              MenuAccessService.cs
  Shared/                MainLayout  LandingLayout  AuthLayout  NavMenu  CustomerChatWidget
                         LoggingErrorBoundary  RedirectToLogin  _DataFormTitle  _SaveCancel  _EmptyGrid
  Validators/            ProductEditValidator.cs  OrderNewValidator.cs
  wwwroot/css/           site.css (staff + transactional)  landing.css (storefront)  bootstrap/
  wwwroot/js/            site.js (scroll spy, cart storage, support chat, overflow fade, smooth scroll)
  wwwroot/images/landing/  hero-bg.jpg  gift-cards.jpg  app-mockup.jpg  location-map.svg  seed/*

Restaurant.Tests/        CartTests  DispatchTests  InvoiceTests  OrderDetailTests  ValidatorTests
```

---

## 21. Glossary

| Term | Meaning here |
|---|---|
| **Parcel** | `OrderType.Parcel` — takeaway / self-pickup. Counter takeaway and online pickup share it |
| **Placed online** | `ORD_Order.PlacedOnline` — separates the "Online Orders" board from the "Counter / POS" board |
| **Pickup code** | 6-char counter code (`23456789ABCDEFGHJKLMNPQRSTUVWXYZ`), generated for online parcels |
| **Hold window** | 8 hours from `ReadyAt`; `PickupDeadline`; after it the order may be released |
| **Serving window** | Per-product daily availability (`AvailableFrom`/`AvailableTo`, midnight-crossing supported) |
| **Menu key** | `AppMenus` string (e.g. `ORD.KitchenBoard`) used for permission checks |
| **Override** | A row in `ADM_UserMenuPermissions` that beats the role default for one user + one menu key |
| **Manager** | A DataAccess class (`MNUCatalogManager`, …) — *not* the `Manager` role. Context disambiguates |
| **Cash drawer** | `ACC_CashSetting.OpeningCash` + cash payments in − cash expenses out |
| **Language A / B / C** | staff back-office / storefront / transactional screen styling (§10) |

---

*Update this file whenever a module, rule, route, menu key or UI pattern changes. It is the contract between
the codebase and any AI or developer who joins next.*
