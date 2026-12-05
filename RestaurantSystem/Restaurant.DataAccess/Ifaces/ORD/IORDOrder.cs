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

    /// <summary>
    /// Assigns (or reassigns) a rider. When the order is <c>Ready</c> it is dispatched
    /// (status → OutForDelivery); otherwise the status is left untouched. Writes exactly one
    /// status-history row and one audit row — callers must not also call UpdateOrderStatus.
    /// </summary>
    bool AssignDeliveryMan(int orderId, int deliveryManId, string userName);

    /// <summary>Removes the rider and hands the order back to the dispatch pool.</summary>
    bool UnassignDeliveryMan(int orderId, string userName, string? reason = null);
    #endregion Order
}
