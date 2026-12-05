using Restaurant.Domain.DLV;
using Restaurant.Domain.ORD;

namespace Restaurant.DataAccess.Ifaces.DLV;

public interface IDLVDelivery
{
    IList<DLV_DeliveryManListDTO> GetAllDeliveryMen();
    DLV_DeliveryMan? GetDeliveryMan(int deliveryManId);
    int CreateDeliveryMan(DLV_DeliveryMan entity);
    bool UpdateDeliveryMan(DLV_DeliveryMan entity);
    bool UpdateAvailability(int deliveryManId, bool isAvailable);
    bool UpdateLocation(int deliveryManId, decimal latitude, decimal longitude);
    IList<ORD_OrderListDTO> GetAssignedOrders(int deliveryManId);

    /// <summary>
    /// Delivery orders that are Ready and not yet assigned to anyone. This is the pool the
    /// Delivery Board assigns from, so it also reports how many active orders each rider is
    /// already carrying (delivery men are listed even when they are marked unavailable —
    /// the board decides whether to allow the assignment).
    /// </summary>
    IList<ORD_OrderListDTO> GetReadyForDeliveryOrders();

    /// <summary>All active delivery men with their current load, ordered by availability.</summary>
    IList<DLV_DeliveryManListDTO> GetDeliveryMenWithLoad();

    /// <summary>
    /// Delivery orders still on their way to a rider — not yet Ready, or Ready but unassigned.
    /// Shown on the Delivery Board so the dispatcher can see what is coming.
    /// </summary>
    IList<ORD_OrderListDTO> GetAwaitingDispatchOrders();

    /// <summary>Every delivery order currently held by a rider (across all riders).</summary>
    IList<ORD_OrderListDTO> GetActiveDeliveryOrders(int? deliveryManId = null);
}
