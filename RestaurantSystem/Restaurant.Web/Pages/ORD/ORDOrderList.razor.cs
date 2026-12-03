using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.Domain;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.ORD;

public partial class ORDOrderList(IORDOrder orders, IDbLogger logger) : SecurityPage
{
    private readonly IORDOrder m_Orders = orders;
    private readonly IDbLogger m_Log = logger;

    public IList<ORD_OrderListDTO> OrderList { get; set; } = new List<ORD_OrderListDTO>();
    public IList<ORD_OrderListDTO> OnlineOrders => OrderList.Where(o => o.IsOnlineOrder).ToList();
    public IList<ORD_OrderListDTO> CounterOrders => OrderList.Where(o => !o.IsOnlineOrder).ToList();
    public string StatusFilter { get; set; } = string.Empty;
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

    private async Task LoadAsync() =>
        OrderList = await Task.Run(() => m_Orders.GetAllOrders(StatusFilter));

    private async Task OnStatusChangedAsync(ChangeEventArgs args)
    {
        try
        {
            StatusFilter = args.Value?.ToString() ?? string.Empty;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task AdvanceAsync(int orderId, OrderStatus next)
    {
        try
        {
            var user = await CurrentUserNameAsync();
            await Task.Run(() => m_Orders.UpdateOrderStatus(orderId, next, user, "Updated from Order Management"));
            Message = $"Order moved to {next}.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            Message = ex.Message;
        }
    }

    private async Task CancelAsync(int orderId)
    {
        try
        {
            var user = await CurrentUserNameAsync();
            await Task.Run(() => m_Orders.UpdateOrderStatus(orderId, OrderStatus.Cancelled, user, "Cancelled by staff"));
            Message = "Order cancelled.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            Message = ex.Message;
        }
    }

    public static OrderStatus? NextStatus(string status) => status switch
    {
        nameof(OrderStatus.Pending) => OrderStatus.Confirmed,
        nameof(OrderStatus.Confirmed) => OrderStatus.Preparing,
        nameof(OrderStatus.Preparing) => OrderStatus.Ready,
        nameof(OrderStatus.Ready) => OrderStatus.OutForDelivery,
        nameof(OrderStatus.OutForDelivery) => OrderStatus.Delivered,
        nameof(OrderStatus.Delivered) => OrderStatus.Completed,
        _ => null
    };

    public static string StatusBadge(string status) => status switch
    {
        nameof(OrderStatus.Pending) => "bg-warning text-dark",
        nameof(OrderStatus.Confirmed) => "bg-primary",
        nameof(OrderStatus.Preparing) => "bg-info text-dark",
        nameof(OrderStatus.Ready) => "bg-success",
        nameof(OrderStatus.OutForDelivery) => "bg-dark",
        nameof(OrderStatus.Delivered) => "bg-success",
        nameof(OrderStatus.Completed) => "bg-secondary",
        nameof(OrderStatus.Cancelled) => "bg-danger",
        _ => "bg-secondary"
    };
}
