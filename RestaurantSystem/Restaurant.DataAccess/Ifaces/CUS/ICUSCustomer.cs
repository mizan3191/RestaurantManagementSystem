using Restaurant.Domain.CUS;
using Restaurant.Domain.DLV;
using Restaurant.Domain.ORD;

namespace Restaurant.DataAccess.Ifaces.CUS;

public interface ICUSCustomer
{
    #region Profile
    CUS_CustomerProfile? GetProfile(string userId);
    int SaveProfile(CUS_CustomerProfile entity);
    #endregion Profile

    #region Online ordering
    IList<ORD_OrderListDTO> GetMyOrders(string userId);
    ORD_Order? GetMyOrder(int orderId, string userId);
    bool CancelMyOrder(int orderId, string userId);
    DLV_DeliveryManListDTO? GetAssignedDeliveryMan(int orderId);
    #endregion Online ordering
}
