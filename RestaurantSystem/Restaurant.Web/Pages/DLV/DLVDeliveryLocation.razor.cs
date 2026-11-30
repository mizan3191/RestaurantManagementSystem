using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.DLV;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.Domain;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.DLV;

public partial class DLVDeliveryLocation(
    IDLVDelivery delivery,
    IORDOrder orders,
    IDbLogger logger) : SecurityPage
{
    private readonly IDLVDelivery m_Delivery = delivery;
    private readonly IORDOrder m_Orders = orders;
    private readonly IDbLogger m_Log = logger;

    public int DeliveryManId { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public string Message { get; set; } = string.Empty;
    public IList<ORD_OrderListDTO> AssignedOrders { get; set; } = new List<ORD_OrderListDTO>();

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
        var men = await Task.Run(() => m_Delivery.GetAllDeliveryMen());
        DeliveryManId = men.FirstOrDefault(m => m.UserId == userId)?.Id ?? 0;

        if (DeliveryManId == 0) return;

        var entity = await Task.Run(() => m_Delivery.GetDeliveryMan(DeliveryManId));
        if (entity is not null)
        {
            Latitude = entity.CurrentLat ?? 0m;
            Longitude = entity.CurrentLng ?? 0m;
        }

        AssignedOrders = await Task.Run(() => m_Delivery.GetAssignedOrders(DeliveryManId));
    }

    private async Task SaveAsync()
    {
        try
        {
            await Task.Run(() => m_Delivery.UpdateLocation(DeliveryManId, Latitude, Longitude));
            Message = "Location updated — customers can see your position on the tracking page.";
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            Message = ex.Message;
        }
    }

    private async Task MarkDeliveredAsync(int orderId)
    {
        try
        {
            var user = await CurrentUserNameAsync();
            await Task.Run(() => m_Orders.UpdateOrderStatus(orderId, OrderStatus.Delivered, user, "Delivered by delivery man"));
            Message = "Order marked as delivered.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            Message = ex.Message;
        }
    }
}
