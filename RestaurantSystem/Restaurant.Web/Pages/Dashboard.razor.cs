using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.DLV;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.DataAccess.Ifaces.PAY;

namespace Restaurant.Web.Pages;

public partial class Dashboard(
    IMNUCatalog catalog,
    IORDOrder orders,
    IPAYFinance finance,
    IDLVDelivery delivery,
    IDbLogger logger) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IORDOrder m_Orders = orders;
    private readonly IPAYFinance m_Finance = finance;
    private readonly IDLVDelivery m_Delivery = delivery;
    private readonly IDbLogger m_Log = logger;

    public int ActiveProducts { get; set; }
    public int OrdersToday { get; set; }
    public int DeliveryMenCount { get; set; }
    public int PaymentCount { get; set; }

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var products = await Task.Run(() => m_Catalog.GetAllProducts());
            var allOrders = await Task.Run(() => m_Orders.GetAllOrders());
            var payments = await Task.Run(() => m_Finance.GetAllPayments());
            var men = await Task.Run(() => m_Delivery.GetAllDeliveryMen());

            ActiveProducts = products.Count(p => p.IsActive);
            OrdersToday = allOrders.Count(o => o.RecordedOn.Date == DateTime.Today);
            PaymentCount = payments.Count;
            DeliveryMenCount = men.Count;
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }
}
