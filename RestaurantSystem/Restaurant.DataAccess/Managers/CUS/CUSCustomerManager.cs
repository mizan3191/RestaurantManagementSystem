using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.CUS;
using Restaurant.DataAccess.Managers.Common;
using Restaurant.Domain;
using Restaurant.Domain.CUS;
using Restaurant.Domain.DLV;
using Restaurant.Domain.ORD;

namespace Restaurant.DataAccess.Managers.CUS;

public class CUSCustomerManager : BaseDataManager, ICUSCustomer
{
    public CUSCustomerManager(IDbContextFactory<RestaurantDbConModel> contextFactory) : base(contextFactory)
    {
    }

    #region Profile

    public CUS_CustomerProfile? GetProfile(string userId)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.CUS_CustomerProfiles.AsNoTracking().FirstOrDefault(p => p.UserId == userId);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public int SaveProfile(CUS_CustomerProfile entity)
    {
        try
        {
            using var _dbContext = NewContext();
            var existing = _dbContext.CUS_CustomerProfiles.FirstOrDefault(p => p.UserId == entity.UserId);
            if (existing is null)
            {
                entity.RecordedOn = DateTime.Now;
                _dbContext.CUS_CustomerProfiles.Add(entity);
                _dbContext.SaveChanges();
                return entity.Id;
            }

            existing.Phone = entity.Phone;
            existing.Address = entity.Address;
            existing.Landmark = entity.Landmark;
            _dbContext.SaveChanges();
            return existing.Id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion Profile

    #region Online ordering

    public IList<ORD_OrderListDTO> GetMyOrders(string userId)
    {
        try
        {
            using var _dbContext = NewContext();
            return (from o in _dbContext.ORD_Orders.AsNoTracking()
                    where o.CustomerId == userId
                    join t in _dbContext.ORD_Tables.AsNoTracking() on o.TableId equals t.Id into tables
                    from t in tables.DefaultIfEmpty()
                    select new ORD_OrderListDTO
                    {
                        Id = o.Id,
                        OrderNumber = o.OrderNumber,
                        OrderType = o.OrderType.ToString(),
                        OrderStatus = o.OrderStatus.ToString(),
                        PaymentStatus = o.PaymentStatus.ToString(),
                        TableNo = t != null ? t.TableNo : null,
                        CustomerName = null,
                        IsOnlineOrder = o.PlacedOnline,
                        PlacedOnline = o.PlacedOnline,
                        TotalAmount = o.TotalAmount,
                        RecordedOn = o.RecordedOn,
                        PickupTime = o.PickupTime,
                        ReadyAt = o.ReadyAt,
                        PickupDeadline = o.PickupDeadline,
                        PrepaymentRequired = o.PrepaymentRequired,
                        DeliveryAddress = o.DeliveryAddress,
                        DeliveryPhone = o.DeliveryPhone,
                        DeliveryLandmark = o.DeliveryLandmark
                    }).OrderByDescending(o => o.RecordedOn).ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public ORD_Order? GetMyOrder(int orderId, string userId)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.ORD_Orders
                .Include(o => o.Items)
                .Include(o => o.StatusHistories)
                .FirstOrDefault(o => o.Id == orderId && o.CustomerId == userId);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool CancelMyOrder(int orderId, string userId)
    {
        try
        {
            using var _dbContext = NewContext();
            var order = _dbContext.ORD_Orders.FirstOrDefault(o => o.Id == orderId && o.CustomerId == userId)
                        ?? throw new InvalidOperationException("Order not found.");

            // Customer can only cancel while still Pending (not yet confirmed by staff)
            if (order.OrderStatus != OrderStatus.Pending)
                throw new InvalidOperationException(
                    order.OrderStatus is OrderStatus.Cancelled
                        ? "This order is already cancelled."
                        : "This order has already been confirmed and can no longer be cancelled. Please contact support.");

            var oldStatus = order.OrderStatus;
            order.OrderStatus = OrderStatus.Cancelled;
            _dbContext.ORD_OrderStatusHistories.Add(new ORD_OrderStatusHistory
            {
                OrderId    = orderId,
                FromStatus = oldStatus,
                ToStatus   = OrderStatus.Cancelled,
                ChangedBy  = userId,
                ChangedAt  = DateTime.Now,
                Reason     = "Cancelled by customer",
                RecordedBy = userId,
                RecordedOn = DateTime.Now
            });

            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public DLV_DeliveryManListDTO? GetAssignedDeliveryMan(int orderId)
    {
        try
        {
            using var _dbContext = NewContext();
            return (from o in _dbContext.ORD_Orders.AsNoTracking()
                    where o.Id == orderId && o.DeliveryManId != null
                    join d in _dbContext.DLV_DeliveryMen.AsNoTracking() on o.DeliveryManId equals d.Id
                    join u in _dbContext.Users.AsNoTracking() on d.UserId equals u.Id into users
                    from u in users.DefaultIfEmpty()
                    select new DLV_DeliveryManListDTO
                    {
                        Id = d.Id,
                        UserId = d.UserId,
                        DisplayName = u != null ? (u.FullName ?? u.UserName ?? d.UserId) : d.UserId,
                        VehicleType = d.VehicleType,
                        IsAvailable = d.IsAvailable,
                        CurrentLat = d.CurrentLat,
                        CurrentLng = d.CurrentLng
                    }).FirstOrDefault();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion Online ordering
}
