using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.DLV;
using Restaurant.DataAccess.Managers.Common;
using Restaurant.Domain.DLV;
using Restaurant.Domain.ORD;

namespace Restaurant.DataAccess.Managers.DLV;

public class DLVDeliveryManager : BaseDataManager, IDLVDelivery
{
    public DLVDeliveryManager(RestaurantDbConModel context) : base(context) { }

    public IList<DLV_DeliveryManListDTO> GetAllDeliveryMen()
    {
        try { return GetListData<DLV_DeliveryManListDTO>("EXEC GetAllDeliveryMen"); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public DLV_DeliveryMan? GetDeliveryMan(int deliveryManId)
    {
        try { return FindEntity<DLV_DeliveryMan>(deliveryManId); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public int CreateDeliveryMan(DLV_DeliveryMan entity)
    {
        try { return AddUpdateEntity(entity); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public bool UpdateDeliveryMan(DLV_DeliveryMan entity)
    {
        try { return UpdateAndArchiveEntity(entity, FindEntity<DLV_DeliveryMan>(entity.Id)); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public bool UpdateAvailability(int deliveryManId, bool isAvailable)
    {
        try
        {
            var entity = FindEntity<DLV_DeliveryMan>(deliveryManId)
                         ?? throw new InvalidOperationException("Delivery man not found.");
            entity.IsAvailable = isAvailable;
            dbModel.SaveChanges();
            return true;
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public bool UpdateLocation(int deliveryManId, decimal latitude, decimal longitude)
    {
        try
        {
            var entity = FindEntity<DLV_DeliveryMan>(deliveryManId)
                         ?? throw new InvalidOperationException("Delivery man not found.");
            entity.CurrentLat = latitude;
            entity.CurrentLng = longitude;
            dbModel.SaveChanges();
            return true;
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public IList<ORD_OrderListDTO> GetAssignedOrders(int deliveryManId)
    {
        try
        {
            return (from o in dbModel.ORD_Orders.AsNoTracking()
                    where o.DeliveryManId == deliveryManId
                    join t in dbModel.ORD_Tables.AsNoTracking() on o.TableId equals t.Id into tables
                    from t in tables.DefaultIfEmpty()
                    join u in dbModel.Users.AsNoTracking() on o.CustomerId equals u.Id into customers
                    from u in customers.DefaultIfEmpty()
                    select new ORD_OrderListDTO
                    {
                        Id = o.Id,
                        OrderNumber = o.OrderNumber,
                        OrderType = o.OrderType.ToString(),
                        OrderStatus = o.OrderStatus.ToString(),
                        PaymentStatus = o.PaymentStatus.ToString(),
                        TableNo = t != null ? t.TableNo : null,
                        CustomerName = u != null ? u.UserName : null,
                        TotalAmount = o.TotalAmount,
                        RecordedOn = o.RecordedOn
                    }).OrderByDescending(o => o.RecordedOn).ToList();
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }
}
