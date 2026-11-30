using Restaurant.Domain;
using Restaurant.Domain.ORD;

namespace Restaurant.DataAccess.Ifaces.ORD;

public interface IORDOrder
{
    #region Order
    IList<ORD_OrderListDTO> GetAllOrders(string? status = null);
    ORD_Order? GetOrder(int orderId);
    int CreateOrder(ORD_Order order, IList<ORD_OrderItem> items, string userName,
        decimal? discountAmount = null, decimal? taxRate = null);
    bool UpdateOrderStatus(int orderId, OrderStatus newStatus, string userName, string? reason = null);
    bool AssignDeliveryMan(int orderId, int deliveryManId, string userName);
    #endregion Order
}
