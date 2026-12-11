namespace Restaurant.Common;

/// <summary>
/// Single source of truth for side-menu keys, routes and role defaults.
/// A per-user override in ADM_UserMenuPermissions always wins over DefaultRoles.
/// </summary>
public sealed class MenuDefinition
{
    public MenuDefinition(string key, string group, string label, string path,
        string[] defaultRoles, string[]? aliases = null)
    {
        Key = key;
        Group = group;
        Label = label;
        Path = path;
        DefaultRoles = defaultRoles;
        Aliases = aliases ?? Array.Empty<string>();
    }

    public string Key { get; }
    public string Group { get; }
    public string Label { get; }
    public string Path { get; }
    public string[] DefaultRoles { get; }
    public string[] Aliases { get; }
}

public static class AppMenus
{
    public const string CategoryList = "MENU.CategoryList";
    public const string ProductList = "MENU.ProductList";
    public const string ProductSizeList = "MENU.ProductSizeList";
    public const string AddonList = "MENU.AddonList";
    public const string SetMenuList = "MENU.SetMenuList";
    public const string TableList = "MENU.TableList";
    public const string OrderNew = "ORD.OrderNew";
    public const string OrderList = "ORD.OrderList";
    public const string CounterOrders = "ORD.CounterOrders";
    public const string KitchenBoard = "ORD.KitchenBoard";
    public const string DeliveryBoard = "DLV.DeliveryBoard";
    public const string CustomerMenu = "CUS.CustomerMenu";
    public const string CustomerOrders = "CUS.CustomerOrders";
    public const string MyLocation = "DLV.MyLocation";
    public const string Register = "SECURITY.Register";
    public const string UserMenuAccess = "ADM.UserMenuAccess";
    public const string UserList = "ADM.UserList";
    public const string AiAnalysis = "ADM.AiAnalysis";
    public const string PaymentList = "PAY.PaymentList";
    public const string DiscountList = "PAY.DiscountList";
    public const string Accounts = "ACC.Accounts";
    public const string ExpenseList = "ACC.ExpenseList";
    public const string MonthlyReport = "ACC.MonthlyReport";
    public const string DeliveryManList = "ADM.DeliveryManList";
    public const string AuditLogList = "ADM.AuditLogList";
    public const string ErrorLogList = "ADM.ErrorLogList";
    public const string DocumentList = "ADM.DocumentList";
    public const string StaffChat      = "CHT.StaffChat";
    public const string CustomerChat   = "CHT.CustomerChat";

    private static readonly string[] s_Manager = { AppConstants.Admin, AppConstants.Manager };
    private static readonly string[] s_Counter = { AppConstants.Admin, AppConstants.Manager, AppConstants.Cashier };
    private static readonly string[] s_Online =
        { AppConstants.Admin, AppConstants.Manager, AppConstants.Cashier, AppConstants.Customer };
    private static readonly string[] s_Delivery =
        { AppConstants.Admin, AppConstants.Manager, AppConstants.DeliveryMan };
    private static readonly string[] s_Staff =
        { AppConstants.Admin, AppConstants.Manager, AppConstants.Cashier, AppConstants.DeliveryMan };

    public static readonly IReadOnlyList<MenuDefinition> All = new[]
    {
        new MenuDefinition(CategoryList, "MENU", "Categories", "/MENU/CategoryList", s_Manager,
            new[] { "/MENU/CategoryEdit" }),
        new MenuDefinition(ProductList, "MENU", "Products", "/MENU/ProductList", s_Manager,
            new[] { "/MENU/ProductEdit" }),
        new MenuDefinition(ProductSizeList, "MENU", "Product Sizes", "/MENU/ProductSizeList", s_Manager,
            new[] { "/MENU/ProductSizeEdit" }),
        new MenuDefinition(AddonList, "MENU", "Addons", "/MENU/AddonList", s_Manager,
            new[] { "/MENU/AddonEdit" }),
        new MenuDefinition(SetMenuList, "MENU", "Set Menus", "/MENU/SetMenuList", s_Manager,
            new[] { "/MENU/SetMenuEdit" }),
        new MenuDefinition(TableList, "MENU", "Tables", "/MENU/TableList", s_Manager,
            new[] { "/MENU/TableEdit" }),

        new MenuDefinition(OrderNew, "ORDERS", "New Order (POS)", "/ORD/OrderNew", s_Counter),
        new MenuDefinition(OrderList, "ORDERS", "Online Orders", "/ORD/OrderList", s_Counter,
            new[] { "/ORD/OnlineOrders", "/ORD/OnlineOrderList", "/ORD/OrderDetail", "/ORD/Invoice" }),
        new MenuDefinition(CounterOrders, "ORDERS", "Counter / POS Orders", "/ORD/CounterOrders", s_Counter,
            new[] { "/ORD/CounterOrderList" }),
        new MenuDefinition(KitchenBoard, "ORDERS", "Kitchen Board", "/ORD/KitchenBoard", s_Counter),
        new MenuDefinition(DeliveryBoard, "ORDERS", "Delivery Board", "/DLV/DeliveryBoard", s_Delivery),

        new MenuDefinition(CustomerMenu, "ONLINE", "Order Online", "/CUS/Menu",
            new[] { AppConstants.Admin, AppConstants.Manager, AppConstants.Cashier, AppConstants.Customer },
            new[] { "/CUS/Checkout" }),
        new MenuDefinition(CustomerOrders, "ONLINE", "My Orders", "/CUS/MyOrders", s_Online,
            new[] { "/CUS/TrackOrder" }),
        new MenuDefinition(CustomerChat, "ONLINE", "Support Chat", "/CHT/Chat",
            new[] { AppConstants.Customer }),
        new MenuDefinition(MyLocation, "ONLINE", "My Location (Delivery Man)", "/DLV/MyLocation", s_Delivery),

        new MenuDefinition(UserMenuAccess, "ADMIN", "User Menu Access", "/ADM/UserMenuAccess", s_Manager),
        new MenuDefinition(UserList, "ADMIN", "User Management", "/ADM/UserList", s_Manager),
        new MenuDefinition(AiAnalysis, "ADMIN", "AI Analysis", "/ADM/AiAnalysis", s_Manager),

        new MenuDefinition(PaymentList, "FINANCE", "Payments", "/PAY/PaymentList", s_Counter),
        new MenuDefinition(DiscountList, "FINANCE", "Discounts", "/PAY/DiscountList", s_Manager,
            new[] { "/PAY/DiscountEdit" }),
        new MenuDefinition(Accounts, "FINANCE", "Money & Profit", "/ACC/Finance", s_Manager,
            new[] { "/ACC/ExpenseEdit" }),
        new MenuDefinition(ExpenseList, "FINANCE", "Purchases & Expenses", "/ACC/ExpenseList", s_Manager),
        new MenuDefinition(MonthlyReport, "FINANCE", "Monthly Report", "/ACC/MonthlyReport", s_Manager),

        new MenuDefinition(DeliveryManList, "ADMIN", "Delivery Men", "/DLV/DeliveryManList", s_Manager,
            new[] { "/DLV/DeliveryManEdit" }),
        new MenuDefinition(AuditLogList, "ADMIN", "Audit Log", "/ADM/AuditLogList", s_Manager),
        new MenuDefinition(ErrorLogList, "ADMIN", "Error Logs", "/ADM/ErrorLogList", s_Manager),
        new MenuDefinition(DocumentList, "ADMIN", "Landing Page Images", "/ADM/DocumentList", s_Manager),
        new MenuDefinition(StaffChat,    "ADMIN", "Customer Support Chat", "/CHT/StaffChat", s_Staff)
    };

    /// <summary>Finds the menu that owns a URL, including edit/detail child pages.</summary>
    public static MenuDefinition? FindByPath(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
            return null;

        var text = uri.Split('?', '#')[0];
        var path = Uri.TryCreate(text, UriKind.Absolute, out var absolute)
            ? absolute.AbsolutePath
            : text;

        path = path.TrimEnd('/');
        if (path.Length == 0)
            return null;

        return All.FirstOrDefault(menu =>
            Matches(path, menu.Path) || menu.Aliases.Any(alias => Matches(path, alias)));
    }

    private static bool Matches(string path, string route)
    {
        var normalized = route.TrimEnd('/');
        return string.Equals(path, normalized, StringComparison.OrdinalIgnoreCase)
               || path.StartsWith(normalized + "/", StringComparison.OrdinalIgnoreCase);
    }
}
