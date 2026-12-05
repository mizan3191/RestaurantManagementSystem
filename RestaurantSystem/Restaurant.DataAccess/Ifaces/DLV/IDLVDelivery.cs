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

    /// <summary>Delivery orders that are Ready and not yet assigned to anyone.</summary>
    IList<ORD_OrderListDTO> GetReadyForDeliveryOrders();
}
