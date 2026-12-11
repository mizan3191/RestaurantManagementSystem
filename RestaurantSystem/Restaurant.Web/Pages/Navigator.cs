namespace Restaurant.Web.Pages;

/// <summary>Never hardcode page URLs in markup — use these constants.</summary>
public static class Navigator
{
    public const string Home = "/";
    public const string Dashboard = "/Dashboard";
    public const string Login = "/Security/Login";
    public const string Logout = "/auth/logout";
    public const string AccessDenied = "/Security/AccessDenied";
    public const string Register = "/Security/Register";
    public const string UserMenuAccess = "/ADM/UserMenuAccess";
    public const string AiAnalysis = "/ADM/AiAnalysis";

    #region MENU
    public const string CategoryList = "/MENU/CategoryList";
    public const string CategoryEdit = "/MENU/CategoryEdit";
    public const string ProductList = "/MENU/ProductList";
    public const string ProductEdit = "/MENU/ProductEdit";
    public const string ProductSizeList = "/MENU/ProductSizeList";
    public const string ProductSizeEdit = "/MENU/ProductSizeEdit";
    public const string AddonList = "/MENU/AddonList";
    public const string AddonEdit = "/MENU/AddonEdit";
    public const string SetMenuList = "/MENU/SetMenuList";
    public const string SetMenuEdit = "/MENU/SetMenuEdit";
    public const string TableList = "/MENU/TableList";
    public const string TableEdit = "/MENU/TableEdit";
    #endregion MENU

    #region ORD
    public const string OrderList = "/ORD/OrderList";
    public const string OnlineOrders = "/ORD/OnlineOrders";
    public const string CounterOrders = "/ORD/CounterOrders";
    public const string OrderNew = "/ORD/OrderNew";
    public const string OrderDetail = "/ORD/OrderDetail";
    public const string KitchenBoard = "/ORD/KitchenBoard";
    public const string Invoice = "/ORD/Invoice";
    #endregion ORD

    #region CUS
    public const string CustomerMenu = "/CUS/Menu";
    public const string CustomerCheckout = "/CUS/Checkout";
    public const string CustomerOrders = "/CUS/MyOrders";
    public const string CustomerTrack = "/CUS/TrackOrder";
    #endregion CUS

    #region ACC
    public const string Accounts = "/ACC/Finance";
    public const string ExpenseList = "/ACC/ExpenseList";
    public const string ExpenseEdit = "/ACC/ExpenseEdit";
    public const string MonthlyReport = "/ACC/MonthlyReport";
    #endregion ACC

    #region PAY
    public const string PaymentList = "/PAY/PaymentList";
    public const string DiscountList = "/PAY/DiscountList";
    public const string DiscountEdit = "/PAY/DiscountEdit";
    #endregion PAY

    #region DLV
    public const string DeliveryManList = "/DLV/DeliveryManList";
    public const string DeliveryManEdit = "/DLV/DeliveryManEdit";
    public const string DeliveryBoard = "/DLV/DeliveryBoard";
    public const string DeliveryLocation = "/DLV/MyLocation";
    #endregion DLV

    #region ADM
    public const string UserList        = "/ADM/UserList";
    public const string AuditLogList     = "/ADM/AuditLogList";
    public const string DocumentList     = "/ADM/DocumentList";
    #endregion ADM

    #region CHT
    public const string CustomerChat = "/CHT/Chat";
    public const string StaffChat    = "/CHT/StaffChat";
    #endregion CHT
}
