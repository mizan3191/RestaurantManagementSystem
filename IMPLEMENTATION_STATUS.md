# Arvex RMS — Implementation Status & Task List

> **Source of truth for what is DONE and what is still TODO.**
> Derived from `PROJECT_MASTER.md` (§18 "Known gaps", §19 "Recipes"), `PROJECT.md` (original blueprint),
> and a line-by-line audit of the actual source on **2026-12-06**.
>
> Baseline check at start of this session: `dotnet build Restaurant.slnx` → **0 errors, 0 warnings**.
>
> **How this file is maintained**
> - `[ ]` = not done · `[~]` = partial · `[x]` = **DONE** (with date + what changed).
> - Work top-down. After finishing **one** item, flip it to `[x]`, add a one-line "Done" note, and commit.
> - If code and this file disagree, the code wins — fix the file.

---

## 0. Snapshot

| Layer | State |
|---|---|
| Solution / layering / conventions | ✅ Complete |
| Domain model (MENU, ORD, PAY, DLV, CUS, ACC, ADM, CHT) | ✅ Complete |
| Managers + interfaces + DI for all 8 modules | ✅ Complete |
| Staff back-office pages (all routes in §9) | ✅ Complete |
| Customer storefront (landing → menu → cart → checkout → tracking → chat) | ✅ Complete |
| Auth (login/register/logout/roles/menu permissions) | ✅ Complete |
| Finance (expenses, cash drawer, profit, monthly report) | ✅ Complete |
| Tests (5 files, pure domain) | ✅ Complete (13 passing) |
| **Hardening / correctness gaps (§18 list)** | ❌ **Mostly open** |
| **Dormant features (add-ons, refunds, table occupancy)** | ❌ **Open** |
| **Reports module (`RPT_`)** | ❌ **Not started** |

**Verdict:** the system is feature-complete against the original brief, but it carries ~12 real
correctness bugs and 3 unfinished features. Those are what the TODO list below fixes.

---

## 1. Legend of phases

| Phase | Theme | Why it matters |
|---|---|---|
| **P1** | Money & data correctness | Wrong money on a receipt is the worst possible bug |
| **P2** | Order state machine integrity | Staff can currently skip/corrupt the workflow |
| **P3** | Customer-facing fixes | Wrong item names on invoice/tracking, loose cancel path |
| **P4** | Dormant features | Add-ons, table occupancy, refunds |
| **P5** | Config & robustness | Tax rate, culture, order-number race |
| **P6** | Reporting | New `RPT_` module |
| **P7** | Docs & cleanup | Stale docs, validation wiring |

---

# P1 — Money & data correctness

### [ ] P1-1 · Fix discount allocation over-allocating to the last line
- **Where:** `Restaurant.DataAccess/Managers/ORD/ORDOrderManager.cs` ~line 310-318
- **Bug:** `share = ReferenceEquals(item, items.Last()) ? remaining : Math.Min(remaining, lineGross)`
  gives the **whole remainder** to the last line without clamping to that line's gross. A line-level
  receipt can show a discount bigger than the line itself (negative `LineTotal`).
- **Fix:** clamp the last line too: `share = Math.Min(remaining, lineGross)`. Any leftover after the loop
  should be absorbed by the order-level `DiscountAmount` (already correct) — never pushed into a line.
- **Acceptance:** for `items = [100, 50]`, `discount = 120` → line discounts `100` and `20`, never `120`.
- **Test:** extend `Restaurant.Tests/OrderDetailTests.cs` (or new `PricingTests.cs`).

### [ ] P1-2 · Remove the hard-coded `$` on the finance pages
- **Where:** `Restaurant.Web/Pages/ACC/ACCFinance.razor` (and `ACCMonthlyReport.razor`) — literal `$` typed
  into markup next to `@Money(...)`.
- **Bug:** renders `$` regardless of culture → a taka shop shows dollars. Double-prefix risk once P5-2 lands.
- **Fix:** delete the literal `$` and let the shared money formatter (P5-2) own the symbol.
- **Acceptance:** grep for `"$"` in `Pages/ACC/` returns no hard-coded currency prefix.

### [ ] P1-3 · Make tax rate a single configurable source
- **Where:** `ORDOrderManager` (`TaxRate`), `ORDOrderNew.razor.cs` (`0.05m`), `CUSCheckout.razor.cs`
  (`TaxPercent = 5`), `ORDInvoice.razor` (label `"Tax (5%)"`).
- **Bug:** 5% is duplicated in 4 places; the invoice label is a hard-coded string.
- **Fix:** add `Tax:DefaultRate` (decimal, e.g. `0.05`) + `Tax:Label` to `appsettings.json`; read once in
  `Program.cs` into a small `ITaxSettings` (or `AppConstants` static seeded at startup); inject into the
  three call sites; build the invoice label from the value (`Tax (5%)`).
- **Acceptance:** changing the config value changes POS, checkout, manager maths **and** the invoice label.

### [ ] P1-4 · Currency culture — make BDT/৳ explicit
- **Where:** `Program.cs` (nothing sets culture) + every `ToString("C")`.
- **Bug:** `"C"` follows server culture (usually `$`). There is no `৳` anywhere.
- **Fix:** in `Program.cs` set `CultureInfo.DefaultThreadCurrentCulture` (and
  `…DefaultThreadCurrentUICulture`) to a culture whose currency is BDT — either register a custom
  `NumberFormatInfo { CurrencySymbol = "৳", CurrencyDecimalDigits = 2 }` on `en-BD`/`bn-BD`, or ship a
  helper `Money.ToDisplay(decimal)`. Keep `decimal` everywhere; **do not** switch to `double`.
- **Acceptance:** `1234.5m.ToString("C")` renders `৳1,234.50` on every page, staff and storefront.

---

# P2 — Order state machine integrity

### [ ] P2-1 · Guard `UpdateOrderStatus` against illegal transitions
- **Where:** `ORDOrderManager.UpdateOrderStatus`
- **Bug:** any caller can jump to any status (e.g. `Pending → Delivered`), because the manager has no
  transition table. Every surface is protected only by its own UI.
- **Fix:** add a pure, testable `ORD_StatusFlow` (Domain) with
  `bool CanTransition(OrderStatus from, OrderStatus to, OrderType type)` implementing §7.3 exactly
  (incl. `Cancelled` reachable from any non-terminal state, and `OutForDelivery`/`Delivered` only for
  `Delivery`). Call it at the top of `UpdateOrderStatus` and throw
  `"Cannot move an order from {from} to {to}."` — **except** when the caller is an admin override path
  (pass an explicit `bool allowOverride = false`).
- **Then:** P2-2 / P2-3 become small UI changes because the manager is now the real guard.
- **Acceptance:** `Parcel` order cannot reach `OutForDelivery`; `Completed` cannot go back to `Preparing`.
- **Test:** new `Restaurant.Tests/StatusFlowTests.cs` covering the full matrix.

### [ ] P2-2 · Order Detail: replace the free status dropdown with legal next steps
- **Where:** `Pages/ORD/ORDOrderDetail.razor(.cs)` — `NewStatus` dropdown currently lists every enum value.
- **Fix:** list only `ORD_StatusFlow.NextStates(Order.OrderStatus, Order.OrderType)`; keep the existing
  prepaid-pickup `Confirmed` block; keep an Admin-only "force status" control (writes an audit row with
  reason `"Manual override"`).
- **Acceptance:** a Cashier cannot skip `Preparing`.

### [ ] P2-3 · Delivery Board: validate the status select against the current status
- **Where:** `Pages/DLV/DLVDeliveryBoard.razor(.cs)` — options come from the static
  `DLV_Dispatch.AllowedStatusChanges`, so `Preparing → Delivered` is selectable.
- **Fix:** build the option list per row from `ORD_StatusFlow.NextStates(order.OrderStatus, Delivery)`
  intersected with `DLV_Dispatch.AllowedStatusChanges`.
- **Acceptance:** a `Preparing` row offers only `OutForDelivery`.

### [ ] P2-4 · Maintain `ORD_Table.IsOccupied`
- **Where:** no code path touches it (verified: zero hits in Managers/Pages outside `MNUTable*`).
- **Fix:** in `ORDOrderManager.CreateOrder` set `Table.IsOccupied = true` for `DineIn`; in
  `UpdateOrderStatus` set it `false` when a dine-in order reaches `Completed` or `Cancelled`
  (only if no other active dine-in order still references that table). Also show live occupancy on
  `MNUTableList` and the POS table picker (disable occupied tables unless the user is Admin/Manager).
- **Acceptance:** create a dine-in order → table shows Occupied; complete it → Free again.
- **Note:** `MNUTableList` already has a manual toggle (`ToggleOccupied`) — keep it as an override.

---

# P3 — Customer-facing fixes

### [ ] P3-1 · Real item names on the invoice and the tracking page
- **Where:** `Pages/ORD/ORDInvoice.razor` line ~69 and `Pages/CUS/CUSTrackOrder.razor` line ~217 render
  `"Product #{id}"` / `"Set Menu #{id}"`.
- **Fix:** resolve names. Cheapest correct route: use `IORDOrder.GetOrder(id)` (already fills `ItemName`,
  `SizeName`, `AddonNames`) in both code-behinds instead of reading `Items` off the raw entity.
  For the customer page keep the ownership guard — add an overload
  `ICUSCustomer.GetMyOrder` that returns the same enriched shape, or have `CUSTrackOrder` call
  `GetMyOrder` for the guard and then `GetOrder` for display.
- **Acceptance:** invoice + tracking show `Chicken Taco (Large)` and the add-on list, not `Product #7`.

### [ ] P3-2 · Track Order must cancel through `CancelMyOrder`
- **Where:** `Pages/CUS/CUSTrackOrder.razor.cs` → `m_Orders.UpdateOrderStatus(...)`
- **Bug:** bypasses the manager's "only `Pending`" guard (§18-11). The button is hidden but the code path is
  loose, and after P2-1 it would be blocked anyway.
- **Fix:** call `m_Customers.CancelMyOrder(Order.Id, userId)` and surface its exception message in a toast.
- **Acceptance:** a `Confirmed` order cannot be cancelled from tracking; the user sees the friendly
  "already confirmed … contact support" message.

### [ ] P3-3 · Serving-window warning on the cart/checkout for stale lines
- **Where:** `CustomerCart` persists to `localStorage` for days; availability is only re-checked in
  `CreateOrder` (which then throws and the customer loses the whole order at submit time).
- **Fix:** on `CUSCheckout.OnInitializedAsync`, re-validate each cart line's product window + `IsActive`
  and show a `cko-error-box`-style inline warning ("*X* is not available right now — remove it to continue")
  **before** submit. Keep the server-side throw as the final guard.
- **Acceptance:** an overnight cart with a breakfast item shows the warning on checkout, not on submit.

---

# P4 — Dormant features

### [ ] P4-1 · Add-ons end-to-end (customer menu)
- **Where:** `MNU_Addon` exists, `ORD_OrderItem.SelectedAddonsJson` exists and is *read* by
  `ORDOrderManager.GetOrder` + Kitchen Board, but **nothing writes it**.
- **Steps:**
  1. `Models/CustomerCart.cs` — add `IReadOnlyList<int> AddonIds` + `decimal AddonTotal` to `CartLine`;
     include add-on price in `UnitPrice`; extend the merge key to `ProductId + SetMenuId + SelectedSizeId + addon signature`.
  2. `Pages/CUS/CUSMenu.razor` — per-card add-on chips (multi-select) fed by `IMNUCatalog.GetAllAddons()`;
     re-render the price live.
  3. `CUSCheckout` — serialize ids into `ORD_OrderItem.SelectedAddonsJson` (`ORD_Fulfillment` has a parser
     but no serializer — add `ToAddonJson(IEnumerable<int>)` next to it).
  4. `ORDOrderManager.CreateOrder` — **re-resolve and re-price** add-ons server-side (currently ignored
     entirely): `unitPrice += Σ addon.Price`, throw if an add-on id is inactive/missing.
  5. Persist to `localStorage` (the cart serializer already round-trips the line object).
- **Acceptance:** add a `+ Cheese` add-on in the menu, it shows on checkout, the receipt total includes it,
  and the Kitchen Board ticket prints `+ Cheese`.

### [ ] P4-2 · Add-ons in the POS (`/ORD/OrderNew`)
- **Where:** `Models/POSLine.cs` has no add-on field.
- **Fix:** same shape as P4-1 — `POSLine.AddonIds`, an add-on multi-select per line, include in the
  page-side total, serialize into `SelectedAddonsJson`. Server-side pricing is shared with P4-1 step 4.
- **Acceptance:** a counter order with an add-on prices and prints identically to an online one.

### [ ] P4-3 · Refund flow
- **Where:** `PaymentStatus.Refunded` exists but is never set; `IPAYFinance` has no refund method.
- **Fix:** add `RefundPayment(paymentId, amount, reason, userName)`:
  insert a negative-amount `PAY_Payment` (or a `PAY_Payment` with `Status = "Refunded"`), recompute
  `order.PaymentStatus` (`Paid → Partial → Refunded` when fully refunded), write audit
  `Action = "PaymentRefunded"`. UI: a Refund action on `PAYPaymentList` + the order detail payment panel,
  Admin/Manager only.
- **Acceptance:** refunding a full payment moves the order to `Refunded` and the finance `Collected`
  figure drops accordingly.

### [ ] P4-4 · Delivery Man list shows real load + coordinates
- **Where:** `GetAllDeliveryMen` (stored procedure) returns no `ActiveOrderCount` / lat / lng → the
  Delivery Man list and the order-detail rider dropdown always show load `0` and no position.
- **Fix:** switch `DLVDeliveryManager.GetAllDeliveryMen` to the EF path used by
  `GetDeliveryMenWithLoad()` (or extend the SP with the two columns + the count). Delete the SP branch.
- **Acceptance:** the list matches the Delivery Board's rider cards.

---

# P5 — Config & robustness

### [ ] P5-1 · Race-proof order numbers
- **Where:** `BaseDataManager.GetNextOrderNumber` → `MAX(RIGHT(OrderNumber,4)) + 1` with no lock.
- **Fix:** do the allocation inside one transaction with `UPDLOCK, HOLDLOCK` on the day's range
  (`SELECT … WITH (UPDLOCK, HOLDLOCK)`), or a dedicated `ORD_OrderSequence(OrderDate, LastNumber)` table
  updated with `UPDATE … OUTPUT`. Keep the `ORD-yyMMdd-0001` shape.
- **Acceptance:** a 20-parallel-order load test produces 20 distinct numbers.

### [ ] P5-2 · Wire FluentValidation into the forms (carefully)
- **Where:** `Program.cs` registers two validators; no `EditForm` uses them (§18-1).
- **Fix:** add `<FluentValidationValidator />` (from `FluentValidation.Blazor` / the ASP.NET integration) to
  `MNUProductEdit` and `ORDOrderNew` **only**, after diffing the validator rules against the manual
  `if (string.IsNullOrWhiteSpace…)` checks so behaviour does not silently change. Then delete the
  duplicated manual checks. Do the remaining forms one at a time in a later pass.
- **Acceptance:** existing unit tests still pass; a blank product name blocks save with a field-level message.

### [ ] P5-3 · Clean up the dead stored-procedure branches
- **Where:** `GetAllProducts`, `GetCustomerProfile`, `GetMyOrders`, `GetAssignedDeliveryMan` SPs are legacy
  (managers use EF). `PROJECT.md` still documents them as live.
- **Fix:** mark them `-- LEGACY, unused` in `Misc/StoredProcedures.sql` (or drop them) and update §6.3 of
  `PROJECT_MASTER.md`.
- **Acceptance:** `PROJECT_MASTER.md` §6.3 and the SQL file agree.

### [ ] P5-4 · Fix the misleading `ORD_Order.CreatedByUserId`
- **Where:** stores a **username**, not an id (§18-2).
- **Fix (preferred):** rename to `CreatedByName` via a migration (`sp_rename` + EF migration), update the
  three writers and the reader. Do **not** start storing an id in a column named `…UserId` as a shortcut.
- **Acceptance:** column name matches its contents; audit/order detail unaffected.

---

# P6 — Reporting (`RPT_` module)

### [ ] P6-1 · Scaffold the `RPT_` module
- **Follow** `PROJECT_MASTER.md` §17.3 exactly: Domain file → `DbSet` (only if a new table is needed —
  reports read existing tables, so probably **no** migration) → `IRPTReport` → `RPTReportManager` →
  DI → `Navigator` constant → `AppMenus` entry (`RPT.*`, default roles `A,M`) → `NavMenu` icon →
  `Pages/RPT/…`.
- **Acceptance:** an empty `/RPT/SalesReport` page loads, appears in the sidebar for Admin/Manager only,
  and `MainLayout` permission checks pass.

### [ ] P6-2 · Sales report (date range, day/week/month grouping)
- **Data:** `ORD_Orders` where `!IsActive && OrderStatus != Cancelled`, grouped by
  `RecordedOn.Date`; columns: orders, gross, discount, tax, net, avg ticket; split by `OrderType`
  and by `PlacedOnline`. Exclude nothing else. Mirror the aggregation style of
  `ACCAccountsManager.GetSummary`.
- **Acceptance:** totals reconcile with `/ACC/Finance` `Sales` for the same month.

### [ ] P6-3 · Product / category performance report
- **Data:** `ORD_OrderItems` joined to `ORD_Orders` (same filter) + `MNU_Products`/`MNU_Categories`;
  quantity sold, revenue, share %; sortable; top-20 default.
- **Acceptance:** the sum of product revenue equals gross sales before tax.

### [ ] P6-4 · Export (CSV) for both reports
- **Fix:** a tiny `CsvExport` helper + a `/api/report-csv?…` minimal endpoint (follow the
  `ProductImageEndpoint` pattern) so the grid can download what is on screen.
- **Acceptance:** downloaded CSV opens in Excel with the right columns and UTF-8 BOM (৳ safe).

---

# P7 — Docs & cleanup

### [ ] P7-1 · Retire or refresh `PROJECT.md`
- `PROJECT_MASTER.md` supersedes it (§18-15). Either delete `PROJECT.md` or replace its body with a
  one-line pointer to the master file. **Decision needed from the owner.**

### [ ] P7-2 · Landing content: move locations / FAQ / hours into the DB (optional)
- Currently hard-coded in `Index.razor.cs` (§18-16). Only images are DB-driven. Low priority — do it only
  if the owner needs to edit copy without a deploy. Would reuse `ADM_ProjectDocument` or a new
  `ADM_SiteContent` table.

### [ ] P7-3 · Remove unused `MNU_Product.ImageUrl` / `MNU_Category.ImageUrl`
- Images are `ImageData` + endpoint (§18-17). Either drop the columns (migration) or start using them as
  the fallback before Unsplash. **Decision needed.**

### [ ] P7-4 · Keep the test suite in sync
- Every P1/P2 change must land with a test. Target: `dotnet test Restaurant.slnx` green, count grows
  from 13 to ~30.

---

## Done log (append newest first)

| Date | Item | What changed |
|---|---|---|
| 2026-12-06 | — | File created. Baseline audit complete: build clean, all 8 modules + every §9 route present, 13 tests passing. No code changed yet. |
