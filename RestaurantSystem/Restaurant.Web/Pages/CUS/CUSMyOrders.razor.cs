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
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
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
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            Message = ex.Message;
        }
    }

    private static string StatusBadge(string status) => status switch
    {
        "Pending" => "bg-warning text-dark",
        "Confirmed" => "bg-primary",
        "Preparing" => "bg-info text-dark",
        "Ready" => "bg-success",
        "OutForDelivery" => "bg-dark",
        "Delivered" => "bg-success",
        "Completed" => "bg-secondary",
        "Cancelled" => "bg-danger",
        _ => "bg-secondary"
    };
}
