using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.CUS;
using Restaurant.Domain;
using Restaurant.Domain.DLV;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.CUS;

public partial class CUSTrackOrder(ICUSCustomer customers, IDbLogger logger) : LivePageBase
{
    private readonly ICUSCustomer m_Customers = customers;
    private readonly IDbLogger m_Log = logger;

    private static readonly OrderStatus[] TrackingSteps =
    [
        OrderStatus.Pending, OrderStatus.Confirmed, OrderStatus.Preparing,
        OrderStatus.Ready, OrderStatus.OutForDelivery, OrderStatus.Delivered, OrderStatus.Completed
    ];

    [SupplyParameterFromQuery(Name = "id")]
    public int Id { get; set; }

    public IList<ORD_OrderListDTO> RecentOrders { get; set; } = new List<ORD_OrderListDTO>();
    public ORD_Order? Order { get; set; }
    public DLV_DeliveryManListDTO? DeliveryMan { get; set; }

    protected override async Task OnInitializedAsync()
    {
        try { await RefreshAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    protected override async Task RefreshAsync()
    {
        try
        {
            var userId = await CurrentUserIdAsync();
            RecentOrders = await Task.Run(() => m_Customers.GetMyOrders(userId));

            var targetId = Id;
            if (targetId <= 0 && RecentOrders.Count > 0)
            {
                var latest = RecentOrders.FirstOrDefault(o =>
                                 o.OrderStatus is not ("Delivered" or "Completed" or "Cancelled"))
                             ?? RecentOrders[0];
                targetId = latest.Id;
                Id = targetId;
            }

            if (targetId <= 0)
            {
                Order = null;
                DeliveryMan = null;
                return;
            }

            Order = await Task.Run(() => m_Customers.GetMyOrder(targetId, userId));
            DeliveryMan = Order is null ? null : await Task.Run(() => m_Customers.GetAssignedDeliveryMan(targetId));
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task OnOrderChanged(ChangeEventArgs args)
    {
        if (int.TryParse(args.Value?.ToString(), out var selectedId) && selectedId > 0)
        {
            Id = selectedId;
            await RefreshAsync();
        }
    }

    private static bool StepReached(OrderStatus current, OrderStatus step)
    {
        if (current == OrderStatus.Cancelled) return false;
        return (int)current >= (int)step;
    }
}
