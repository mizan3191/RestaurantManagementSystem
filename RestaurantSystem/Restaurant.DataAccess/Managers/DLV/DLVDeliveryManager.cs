using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.DLV;
using Restaurant.DataAccess.Managers.Common;
using Restaurant.Domain;
using Restaurant.Domain.DLV;
using Restaurant.Domain.ORD;

namespace Restaurant.DataAccess.Managers.DLV;

public class DLVDeliveryManager : BaseDataManager, IDLVDelivery
{
    public DLVDeliveryManager(IDbContextFactory<RestaurantDbConModel> contextFactory) : base(contextFactory)
    {
    }

    public IList<DLV_DeliveryManListDTO> GetAllDeliveryMen()
    {
        try
        {
            return GetListData<DLV_DeliveryManListDTO>("EXEC GetAllDeliveryMen");
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public DLV_DeliveryMan? GetDeliveryMan(int deliveryManId)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.DLV_DeliveryMen.FirstOrDefault(c => c.Id == deliveryManId);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public int CreateDeliveryMan(DLV_DeliveryMan entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.DLV_DeliveryMen.Add(entity);
            _dbContext.SaveChanges();
            return entity.Id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateDeliveryMan(DLV_DeliveryMan entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.DLV_DeliveryMen.Update(entity);
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateAvailability(int deliveryManId, bool isAvailable)
    {
        try
        {
            using var _dbContext = NewContext();
            var entity = _dbContext.DLV_DeliveryMen.Find(deliveryManId)
                         ?? throw new InvalidOperationException("Delivery man not found.");
            entity.IsAvailable = isAvailable;
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateLocation(int deliveryManId, decimal latitude, decimal longitude)
    {
        try
        {
            using var _dbContext = NewContext();
            var entity = _dbContext.DLV_DeliveryMen.Find(deliveryManId)
                         ?? throw new InvalidOperationException("Delivery man not found.");
            entity.CurrentLat = latitude;
            entity.CurrentLng = longitude;
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public IList<ORD_OrderListDTO> GetAssignedOrders(int deliveryManId)
    {
        try
        {
            using var _dbContext = NewContext();
            return (from o in _dbContext.ORD_Orders.AsNoTracking()
                    where o.DeliveryManId == deliveryManId
                       && o.OrderStatus != OrderStatus.Delivered
                       && o.OrderStatus != OrderStatus.Completed
                       && o.OrderStatus != OrderStatus.Cancelled
                    join t in _dbContext.ORD_Tables.AsNoTracking() on o.TableId equals t.Id into tables
                    from t in tables.DefaultIfEmpty()
                    join u in _dbContext.Users.AsNoTracking() on o.CustomerId equals u.Id into customers
                    from u in customers.DefaultIfEmpty()
                    select new ORD_OrderListDTO
                    {
                        Id            = o.Id,
                        OrderNumber   = o.OrderNumber,
                        OrderType     = o.OrderType.ToString(),
                        OrderStatus   = o.OrderStatus.ToString(),
                        PaymentStatus = o.PaymentStatus.ToString(),
                        TableNo       = t != null ? t.TableNo : null,
                        CustomerName  = u != null ? u.UserName : null,
                        TotalAmount   = o.TotalAmount,
                        RecordedOn    = o.RecordedOn
                    }).OrderByDescending(o => o.RecordedOn).ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public IList<ORD_OrderListDTO> GetReadyForDeliveryOrders()
    {
        try
        {
            using var _dbContext = NewContext();
            return (from o in _dbContext.ORD_Orders.AsNoTracking()
                    where o.OrderType == OrderType.Delivery
                       && o.OrderStatus == OrderStatus.Ready
                       && o.DeliveryManId == null
                       && o.IsActive
                    join u in _dbContext.Users.AsNoTracking() on o.CustomerId equals u.Id into customers
                    from u in customers.DefaultIfEmpty()
                    select new ORD_OrderListDTO
                    {
                        Id            = o.Id,
                        OrderNumber   = o.OrderNumber,
                        OrderType     = o.OrderType.ToString(),
                        OrderStatus   = o.OrderStatus.ToString(),
                        PaymentStatus = o.PaymentStatus.ToString(),
                        CustomerName  = u != null ? (u.FullName ?? u.UserName) : null,
                        IsOnlineOrder = o.PlacedOnline,
                        TotalAmount   = o.TotalAmount,
                        RecordedOn    = o.RecordedOn
                    }).OrderBy(o => o.RecordedOn).ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }
}
