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
            Order = await Task.Run(() => m_Customers.GetMyOrder(Id, userId));
            DeliveryMan = Order is null ? null : await Task.Run(() => m_Customers.GetAssignedDeliveryMan(Id));
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private static bool StepReached(OrderStatus current, OrderStatus step)
    {
        if (current == OrderStatus.Cancelled) return false;
        return (int)current >= (int)step;
    }

    private static string StatusBadge(OrderStatus status) => status switch
    {
        OrderStatus.Pending => "bg-warning text-dark",
        OrderStatus.Confirmed => "bg-primary",
        OrderStatus.Preparing => "bg-info text-dark",
        OrderStatus.Ready => "bg-success",
        OrderStatus.OutForDelivery => "bg-dark",
        OrderStatus.Delivered => "bg-success",
        OrderStatus.Completed => "bg-secondary",
        OrderStatus.Cancelled => "bg-danger",
        _ => "bg-secondary"
    };
}
