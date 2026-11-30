using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.CUS;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.CUS;

public partial class CUSMyOrders(ICUSCustomer customers, IDbLogger logger) : SecurityPage
{
    private readonly ICUSCustomer m_Customers = customers;
    private readonly IDbLogger m_Log = logger;

    public IList<ORD_OrderListDTO> Orders { get; set; } = new List<ORD_OrderListDTO>();
    public string Message { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try { await LoadAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }

    private async Task LoadAsync()
    {
        var userId = await CurrentUserIdAsync();
        Orders = await Task.Run(() => m_Customers.GetMyOrders(userId));
    }

    private async Task CancelAsync(int orderId)
    {
        try
        {
            var userId = await CurrentUserIdAsync();
            await Task.Run(() => m_Customers.CancelMyOrder(orderId, userId));
            Message = "Order cancelled.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            Message = ex.Message;
        }
    }
}
