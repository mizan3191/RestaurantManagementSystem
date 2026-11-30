----------------------------------------------------------------------------------------------
-- Arvex RMS — sample MASTER DATA (safe to re-run; nothing is duplicated)
-- Run with:  sqlcmd -S "DESKTOP-QJN4D7V\SQLEXPRESS" -E -d RestaurantManagement -i "docs\UserManual\MasterData_Sample.sql"
-- Or open the file in SSMS and press F5.
--
-- UI vs SQL:
--   Products ...... UI: MENU > Products > Edit / /MENU/ProductEdit
--   Tables ........ UI: MENU > Tables > [Table no] [Capacity] > Add Table
--   Discounts ..... UI: FINANCE > Discounts (Admin/Manager)
--   Delivery Men .. UI: ADMIN > Delivery Men (needs an existing AspNetUsers.Id)
--   Categories .... SQL ONLY (the Categories page is read-only)
--   Set Menus ..... SQL ONLY (the Set Menus page is read-only)
--   Sizes ......... SQL ONLY (no size page exists)
----------------------------------------------------------------------------------------------
SET NOCOUNT ON;
DECLARE @now datetime2(7) = SYSDATETIME();

----------------------------------------------------------------------------------------------
-- 1) CATEGORIES — add a few. "Beverages" already exists from the seed, so it is skipped.
----------------------------------------------------------------------------------------------
INSERT INTO MNU_Categories (Name, ImageUrl, DisplayOrder, IsActive, RecordedBy, RecordedOn)
SELECT v.Name, NULL, v.DisplayOrder, 1, N'manual', @now
FROM (VALUES
        (N'Beverages',     1),
        (N'Rice & Curry',  2),
        (N'Snacks',        3),
        (N'Desserts',      4)
     ) AS v(Name, DisplayOrder)
WHERE NOT EXISTS (SELECT 1 FROM MNU_Categories c WHERE c.Name = v.Name);

DECLARE @catBeverages int = (SELECT Id FROM MNU_Categories WHERE Name = N'Beverages');
DECLARE @catRice      int = (SELECT Id FROM MNU_Categories WHERE Name = N'Rice & Curry');
DECLARE @catSnacks    int = (SELECT Id FROM MNU_Categories WHERE Name = N'Snacks');
DECLARE @catDesserts  int = (SELECT Id FROM MNU_Categories WHERE Name = N'Desserts');

----------------------------------------------------------------------------------------------
-- 2) PRODUCTS — "Classic Coffee" already exists from the seed, so it is skipped.
--    HasSize = 1 enables the size dropdown in POS / online menu.
----------------------------------------------------------------------------------------------
INSERT INTO MNU_Products (Name, Description, Price, CategoryId, ImageUrl, HasSize, IsActive, RecordedBy, RecordedOn)
SELECT v.Name, v.Description, v.Price, v.CategoryId, NULL, v.HasSize, 1, N'manual', @now
FROM (VALUES
        (N'Classic Coffee', N'Hot brewed coffee',           120.00, @catBeverages, 0),
        (N'Masala Tea',     N'Tea with spices',              60.00, @catBeverages, 0),
        (N'Plain Rice',     N'Steamed rice',                 80.00, @catRice,      0),
        (N'Chicken Curry',  N'Chicken curry with gravy',    220.00, @catRice,      1),
        (N'Chicken Biryani',N'Basmati biryani with chicken',280.00, @catRice,      0),
        (N'Samosa',         N'Two pieces',                   40.00, @catSnacks,    0),
        (N'Chocolate Cake', N'One slice',                   150.00, @catDesserts,  0)
     ) AS v(Name, Description, Price, CategoryId, HasSize)
WHERE NOT EXISTS (SELECT 1 FROM MNU_Products p WHERE p.Name = v.Name);

DECLARE @prodTea      int = (SELECT Id FROM MNU_Products WHERE Name = N'Masala Tea');
DECLARE @prodCurry    int = (SELECT Id FROM MNU_Products WHERE Name = N'Chicken Curry');
DECLARE @prodRice     int = (SELECT Id FROM MNU_Products WHERE Name = N'Plain Rice');
DECLARE @prodBiryani  int = (SELECT Id FROM MNU_Products WHERE Name = N'Chicken Biryani');

----------------------------------------------------------------------------------------------
-- 3) PRODUCT SIZES — optional, only for products with HasSize = 1.
--    POS shows these in the "-- size --" dropdown and adds AdditionalPrice.
----------------------------------------------------------------------------------------------
DECLARE @curryId int = (SELECT Id FROM MNU_Products WHERE Name = N'Chicken Curry');
INSERT INTO MNU_ProductSizes (ProductId, SizeName, AdditionalPrice, IsActive, RecordedBy, RecordedOn)
SELECT @curryId, v.SizeName, v.Extra, 1, N'manual', @now
FROM (VALUES (N'Regular', 0.00), (N'Large', 40.00)) AS v(SizeName, Extra)
WHERE NOT EXISTS (
    SELECT 1 FROM MNU_ProductSizes s WHERE s.ProductId = @curryId AND s.SizeName = v.SizeName
);

----------------------------------------------------------------------------------------------
-- 4) SET MENUS / COMBOS — then link their items.
----------------------------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM MNU_SetMenus WHERE Name = N'Lunch Combo')
BEGIN
    INSERT INTO MNU_SetMenus (Name, Description, Price, ImageUrl, IsActive, RecordedBy, RecordedOn)
    VALUES (N'Lunch Combo', N'Curry + rice + tea', 300.00, NULL, 1, N'manual', @now);
END

DECLARE @comboId int = (SELECT Id FROM MNU_SetMenus WHERE Name = N'Lunch Combo');

INSERT INTO MNU_SetMenuItems (SetMenuId, ProductId, Quantity, IsActive, RecordedBy, RecordedOn)
SELECT @comboId, v.ProductId, v.Qty, 1, N'manual', @now
FROM (VALUES
        (@prodCurry, 1),
        (@prodRice,  1),
        (@prodTea,   1)
     ) AS v(ProductId, Qty)
WHERE NOT EXISTS (
    SELECT 1 FROM MNU_SetMenuItems i WHERE i.SetMenuId = @comboId AND i.ProductId = v.ProductId
);

----------------------------------------------------------------------------------------------
-- 5) DINE-IN TABLES — required before a Dine-In POS order.
----------------------------------------------------------------------------------------------
INSERT INTO ORD_Tables (TableNo, Capacity, IsOccupied, IsActive, RecordedBy, RecordedOn)
SELECT v.TableNo, v.Capacity, 0, 1, N'manual', @now
FROM (VALUES
        (N'T01', 2), (N'T02', 2), (N'T03', 4), (N'T04', 4), (N'T05', 6)
     ) AS v(TableNo, Capacity)
WHERE NOT EXISTS (SELECT 1 FROM ORD_Tables t WHERE t.TableNo = v.TableNo);

----------------------------------------------------------------------------------------------
-- 6) OPTIONAL — DISCOUNT (Admin/Manager can also add this in FINANCE > Discounts).
--    DiscountType: 1 = Percentage, 2 = Fixed.  Scope: 1 = Order, 2 = Product, 3 = SetMenu.
----------------------------------------------------------------------------------------------
-- INSERT INTO PAY_Discounts
--   (Name, Code, DiscountType, Value, Scope, MinPurchaseAmount, MaxDiscountAmount,
--    ValidFrom, ValidTo, ApplicableRole, IsActive, RecordedBy, RecordedOn)
-- VALUES
--   (N'Opening 10%', N'OPEN10', 1, 10.00, 1, 0.00, 100.00,
--    @now, DATEADD(YEAR, 1, @now), N'Cashier', 1, N'manual', @now);

----------------------------------------------------------------------------------------------
-- 7) OPTIONAL — DELIVERY MAN. Needs an existing Identity user id:
--    SELECT Id, Email FROM AspNetUsers ORDER BY Email;
--    Then use that Id below (the UI ADMIN > Delivery Men asks for the same id).
----------------------------------------------------------------------------------------------
-- DECLARE @userId nvarchar(450) = (SELECT TOP 1 Id FROM AspNetUsers WHERE Email = N'rider@example.com');
-- IF @userId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DLV_DeliveryMen WHERE UserId = @userId)
--     INSERT INTO DLV_DeliveryMen (UserId, VehicleType, IsAvailable, IsActive, RecordedBy, RecordedOn)
--     VALUES (@userId, N'Bike', 1, 1, N'manual', @now);

----------------------------------------------------------------------------------------------
-- VERIFY — these are exactly the lists the app reads.
----------------------------------------------------------------------------------------------
SELECT 'Categories' AS List, COUNT(*) AS Rows FROM MNU_Categories
UNION ALL SELECT 'Products',    COUNT(*) FROM MNU_Products
UNION ALL SELECT 'Sizes',       COUNT(*) FROM MNU_ProductSizes
UNION ALL SELECT 'SetMenus',    COUNT(*) FROM MNU_SetMenus
UNION ALL SELECT 'SetMenuItems',COUNT(*) FROM MNU_SetMenuItems
UNION ALL SELECT 'Tables',      COUNT(*) FROM ORD_Tables;

SELECT c.Name AS Category, p.Name AS Product, p.Price, p.HasSize
FROM MNU_Products p JOIN MNU_Categories c ON c.Id = p.CategoryId
ORDER BY c.DisplayOrder, p.Name;
