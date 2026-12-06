----------------------------------------------------------------------------------------------
-- RESTAURANT MANAGEMENT SYSTEM — STORED PROCEDURES
-- Follows PROJECT.md section 21 layout. Developer runs this file manually in SQL Server.
----------------------------------------------------------------------------------------------
-- DROP STATEMENTS GOES BELOW HERE
-- (none — new script)
-- ANSI AND QUOTED OFF STORED PROCS
SET ANSI_NULLS OFF
GO
SET QUOTED_IDENTIFIER OFF
GO
-- ALL NEW AND UPDATED ANSI AND QUOTED OFF PROCS GOES BELOW
-- ANSI AND QUOTED ON STORED PROCS
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
-- ALL NEW AND UPDATED ANSI AND QUOTED ON PROCS GOES BELOW

/************************************************************
Original Script Date: 2026-11-29

References
API:
Manager: MNUCatalogManager
Page: MENU/ProductList

Description: Returns the active/inactive product list with category name for the product grid.

Change History:
Date of Check-in:29-Nov-26    Developer: <developer name>
***************************************************************/
CREATE OR ALTER PROCEDURE [dbo].[GetAllProducts]
AS
BEGIN
	SET NOCOUNT ON;
	SELECT
		P.Id,
		P.Name,
		P.CategoryId,
		ISNULL(C.Name, '') AS CategoryName,
		P.Price,
		P.HasSize,
		P.IsActive,
		P.AvailableFrom,
		P.AvailableTo,
		CASE WHEN P.ImageData IS NOT NULL THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS HasImage
	FROM [MNU_Products] P
	LEFT JOIN [MNU_Categories] C ON C.Id = P.CategoryId
	WHERE P.IsActive = 1
	ORDER BY C.DisplayOrder, P.Name
END
GO

/************************************************************
Original Script Date: 2026-11-29

References
API:
Manager: MNUCatalogManager
Page: MENU/SetMenuList

Description: Returns set menus with their item count for the combo grid.

Change History:
Date of Check-in:29-Nov-26    Developer: <developer name>
***************************************************************/
CREATE OR ALTER PROCEDURE [dbo].[GetAllSetMenus]
AS
BEGIN
	SET NOCOUNT ON;
	SELECT
		S.Id,
		S.Name,
		S.Price,
		ISNULL(COUNT(SI.Id), 0) AS ItemCount,
		S.IsActive,
		CASE WHEN S.ImageData IS NOT NULL AND DATALENGTH(S.ImageData) > 0
		     THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS HasImage
	FROM [MNU_SetMenus] S
	LEFT JOIN [MNU_SetMenuItems] SI ON SI.SetMenuId = S.Id AND SI.IsActive = 1
	GROUP BY S.Id, S.Name, S.Price, S.IsActive,
	         CASE WHEN S.ImageData IS NOT NULL AND DATALENGTH(S.ImageData) > 0
	              THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END
	ORDER BY S.Name
END
GO

/************************************************************
Original Script Date: 2026-11-29

References
API:
Manager: PAYFinanceManager
Page: PAY/PaymentList

Description: Returns payments with their order number for the payment grid.

Change History:
Date of Check-in:29-Nov-26    Developer: <developer name>
***************************************************************/
CREATE OR ALTER PROCEDURE [dbo].[GetAllPayments]
AS
BEGIN
	SET NOCOUNT ON;
	SELECT
		PM.Id,
		PM.OrderId,
		ISNULL(O.OrderNumber, '') AS OrderNumber,
		PM.Amount,
		CASE PM.PaymentMethod
			WHEN 1 THEN 'Cash'
			WHEN 2 THEN 'Card'
			WHEN 3 THEN 'Online'
			WHEN 4 THEN 'Split'
			ELSE 'Other'
		END AS PaymentMethod,
		PM.TransactionId,
		PM.PaidAt
	FROM [PAY_Payments] PM
	LEFT JOIN [ORD_Orders] O ON O.Id = PM.OrderId
	ORDER BY PM.PaidAt DESC
END
GO

/************************************************************
Original Script Date: 2026-11-29

References
API:
Manager: PAYFinanceManager
Page: PAY/DiscountList

Description: Returns all discount definitions for the discount grid.

Change History:
Date of Check-in:29-Nov-26    Developer: <developer name>
***************************************************************/
CREATE OR ALTER PROCEDURE [dbo].[GetAllDiscounts]
AS
BEGIN
	SET NOCOUNT ON;
	SELECT
		D.Id,
		D.Name,
		D.Code,
		D.DiscountType,
		D.Value,
		D.Scope,
		D.ApplicableRole,
		D.IsActive
	FROM [PAY_Discounts] D
	ORDER BY D.Name
END
GO

/************************************************************
Original Script Date: 2026-11-29

References
API:
Manager: DLVDeliveryManager
Page: DLV/DeliveryManList

Description: Returns delivery men with their Identity user display name.

Change History:
Date of Check-in:29-Nov-26    Developer: <developer name>
***************************************************************/
CREATE OR ALTER PROCEDURE [dbo].[GetAllDeliveryMen]
AS
BEGIN
	SET NOCOUNT ON;
	SELECT
		DM.Id,
		DM.UserId,
		ISNULL(AU.UserName, DM.UserId) AS DisplayName,
		DM.VehicleType,
		DM.IsAvailable
	FROM [DLV_DeliveryMen] DM
	LEFT JOIN [AspNetUsers] AU ON AU.Id = DM.UserId
	ORDER BY DM.Id
END
GO

/************************************************************
Original Script Date: 2026-11-29

References
API:
Manager: ORDOrderManager
Page: ORD/OrderNew

Description: Generates the next daily order sequence for a given prefix.

Change History:
Date of Check-in:29-Nov-26    Developer: <developer name>
***************************************************************/
CREATE OR ALTER PROCEDURE [dbo].[GetNextOrderNumber]
	@prefix nvarchar(50)
AS
BEGIN
	SET NOCOUNT ON;
	DECLARE @next int;
	SELECT @next = ISNULL(MAX(CAST(RIGHT(OrderNumber, 4) AS int)), 0) + 1
	FROM [ORD_Orders]
	WHERE OrderNumber LIKE @prefix + '%';

	SELECT @next AS NextNumber;
END
GO

/************************************************************
Original Script Date: 2026-11-29

References
API:
Manager: CUSCustomerManager
Page: CUS/Checkout

Description: Returns the delivery profile linked to an Identity user.

Change History:
Date of Check-in:29-Nov-26    Developer: <developer name>
***************************************************************/
CREATE OR ALTER PROCEDURE [dbo].[GetCustomerProfile]
	@userId nvarchar(450)
AS
BEGIN
	SET NOCOUNT ON;
	SELECT
		C.Id,
		C.UserId,
		C.Phone,
		C.Address,
		C.Landmark
	FROM [CUS_CustomerProfiles] C
	WHERE C.UserId = @userId AND C.IsActive = 1
END
GO

/************************************************************
Original Script Date: 2026-11-29

References
API:
Manager: CUSCustomerManager
Page: CUS/MyOrders

Description: Returns only the orders placed by the given online customer.

Change History:
Date of Check-in:29-Nov-26    Developer: <developer name>
***************************************************************/
CREATE OR ALTER PROCEDURE [dbo].[GetMyOrders]
	@userId nvarchar(450)
AS
BEGIN
	SET NOCOUNT ON;
	SELECT
		O.Id,
		O.OrderNumber,
		O.OrderType,
		O.OrderStatus,
		O.PaymentStatus,
		O.TotalAmount,
		O.RecordedOn
	FROM [ORD_Orders] O
	WHERE O.CustomerId = @userId AND O.IsActive = 1
	ORDER BY O.RecordedOn DESC
END
GO

/************************************************************
Original Script Date: 2026-11-29

References
API:
Manager: CUSCustomerManager
Page: CUS/TrackOrder

Description: Returns the assigned delivery man together with live coordinates.

Change History:
Date of Check-in:29-Nov-26    Developer: <developer name>
***************************************************************/
CREATE OR ALTER PROCEDURE [dbo].[GetAssignedDeliveryMan]
	@orderId int
AS
BEGIN
	SET NOCOUNT ON;
	SELECT
		DM.Id,
		DM.UserId,
		ISNULL(AU.FullName, ISNULL(AU.UserName, DM.UserId)) AS DisplayName,
		DM.VehicleType,
		DM.IsAvailable,
		DM.CurrentLat,
		DM.CurrentLng
	FROM [ORD_Orders] O
	INNER JOIN [DLV_DeliveryMen] DM ON DM.Id = O.DeliveryManId
	LEFT JOIN [AspNetUsers] AU ON AU.Id = DM.UserId
	WHERE O.Id = @orderId
END
GO
