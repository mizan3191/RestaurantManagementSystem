using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.DataAccess.Managers.Common;
using Restaurant.Domain;
using Restaurant.Domain.MENU;
using Restaurant.Domain.ORD;

namespace Restaurant.DataAccess.Managers.ORD;

public class ORDOrderManager : BaseDataManager, IORDOrder
{
    private const decimal TaxRate = 0.05m;

    public ORDOrderManager(IDbContextFactory<RestaurantDbConModel> contextFactory) : base(contextFactory)
    {
    }

    #region Order

    public IList<ORD_OrderListDTO> GetAllOrders(string? status = null)
    {
        try
        {
            using var _dbContext = NewContext();
            var query = _dbContext.ORD_Orders.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<OrderStatus>(status, true, out var parsed))
                query = query.Where(o => o.OrderStatus == parsed);

            return (from o in query
                    join t in _dbContext.ORD_Tables.AsNoTracking() on o.TableId equals t.Id into tables
                    from t in tables.DefaultIfEmpty()
                    join u in _dbContext.Users.AsNoTracking() on o.CustomerId equals u.Id into customers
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
                        IsOnlineOrder = o.OrderType == OrderType.Delivery
                                        && o.CustomerId != null
                                        && u != null
                                        && (o.RecordedBy == u.UserName || o.CreatedByUserId == u.UserName),
                        TotalAmount = o.TotalAmount,
                        RecordedOn = o.RecordedOn
                    })
                .OrderByDescending(o => o.RecordedOn)
                .ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public ORD_Order? GetOrder(int orderId)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.ORD_Orders
                .Include(o => o.Items)
                .Include(o => o.StatusHistories)
                .FirstOrDefault(o => o.Id == orderId);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public int CreateOrder(ORD_Order order, IList<ORD_OrderItem> items, string userName,
        decimal? discountAmount = null, decimal? taxRate = null)
    {
        try
        {
            using var _dbContext = NewContext();
            if (order.OrderType == OrderType.DineIn && !order.TableId.HasValue)
                throw new InvalidOperationException("Dine-In orders require a table.");
            if (order.OrderType == OrderType.Delivery && string.IsNullOrWhiteSpace(order.CustomerId))
                throw new InvalidOperationException("Delivery orders require a customer.");

            var now = DateTime.Now;
            order.OrderNumber = GetNextOrderNumber();
            order.OrderStatus = OrderStatus.Pending;
            order.PaymentStatus = PaymentStatus.Unpaid;
            order.RecordedOn = now;
            order.RecordedBy = userName;
            order.CreatedByUserId = userName;

            foreach (var item in items)
            {
                if (!item.ProductId.HasValue && !item.SetMenuId.HasValue)
                    throw new InvalidOperationException("Every order item must reference a product or set menu.");

                decimal unitPrice;
                if (item.ProductId.HasValue)
                {
                    var product = _dbContext.MNU_Products.Find(item.ProductId.Value)
                                  ?? throw new InvalidOperationException("Product not found.");

                    if (!MNU_Availability.IsAvailableAt(product.AvailableFrom, product.AvailableTo, now.TimeOfDay))
                    {
                        throw new InvalidOperationException(
                            $"'{product.Name}' is not available right now " +
                            $"({MNU_Availability.DescribeWindow(product.AvailableFrom, product.AvailableTo)}).");
                    }

                    unitPrice = product.Price;
                    if (item.SelectedSizeId.HasValue)
                    {
                        var size = _dbContext.MNU_ProductSizes.Find(item.SelectedSizeId.Value);
                        if (size is not null) unitPrice += size.AdditionalPrice;
                    }
                }
                else
                {
                    var setMenu = _dbContext.MNU_SetMenus.Find(item.SetMenuId!.Value)
                                  ?? throw new InvalidOperationException("Set menu not found.");
                    unitPrice = setMenu.Price;
                }

                item.UnitPrice = unitPrice;
                item.LineTotal = (unitPrice * item.Quantity) - item.ItemDiscountAmount;
                item.RecordedOn = now;
                item.RecordedBy = userName;
            }

            order.SubTotal = items.Sum(i => i.UnitPrice * i.Quantity);

            var effectiveTaxRate = taxRate ?? TaxRate;
            if (effectiveTaxRate < 0m || effectiveTaxRate > 1m)
                throw new InvalidOperationException("Tax rate must be between 0% and 100%.");

            decimal effectiveDiscount;
            if (discountAmount.HasValue)
            {
                if (discountAmount.Value < 0m)
                    throw new InvalidOperationException("Discount cannot be negative.");
                if (discountAmount.Value > order.SubTotal)
                    throw new InvalidOperationException("Discount cannot exceed the subtotal.");
                effectiveDiscount = discountAmount.Value;

                var remaining = effectiveDiscount;
                foreach (var item in items)
                {
                    var lineGross = item.UnitPrice * item.Quantity;
                    var share = ReferenceEquals(item, items.Last()) ? remaining : Math.Min(remaining, lineGross);
                    item.ItemDiscountAmount = share;
                    item.LineTotal = lineGross - share;
                    remaining -= share;
                }
            }
            else
            {
                effectiveDiscount = items.Sum(i => i.ItemDiscountAmount);
            }

            order.DiscountAmount = effectiveDiscount;
            order.TaxAmount = (order.SubTotal - order.DiscountAmount) * effectiveTaxRate;
            order.TotalAmount = order.SubTotal - order.DiscountAmount + order.TaxAmount;
            order.Items = items;

            order.StatusHistories.Add(new ORD_OrderStatusHistory
            {
                FromStatus = OrderStatus.Pending,
                ToStatus = OrderStatus.Pending,
                ChangedBy = userName,
                ChangedAt = now,
                Reason = "Order created",
                RecordedOn = now,
                RecordedBy = userName
            });

            _dbContext.ORD_Orders.Add(order);
            _dbContext.SaveChanges();
            return order.Id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateOrderStatus(int orderId, OrderStatus newStatus, string userName, string? reason = null)
    {
        try
        {
            using var _dbContext = NewContext();
            var order = _dbContext.ORD_Orders.Find(orderId)
                        ?? throw new InvalidOperationException("Order not found.");
            var oldStatus = order.OrderStatus;
            order.OrderStatus = newStatus;

            _dbContext.ORD_OrderStatusHistories.Add(new ORD_OrderStatusHistory
            {
                OrderId = orderId,
                FromStatus = oldStatus,
                ToStatus = newStatus,
                ChangedBy = userName,
                ChangedAt = DateTime.Now,
                Reason = reason,
                RecordedBy = userName,
                RecordedOn = DateTime.Now
            });

            _dbContext.ADM_AuditLogs.Add(new Domain.ADM.ADM_AuditLog
            {
                EntityName = nameof(ORD_Order),
                EntityId = orderId.ToString(),
                Action = "StatusChanged",
                OldValues = oldStatus.ToString(),
                NewValues = newStatus.ToString(),
                UserId = userName,
                Timestamp = DateTime.Now,
                RecordedOn = DateTime.Now,
                RecordedBy = userName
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

    public bool AssignDeliveryMan(int orderId, int deliveryManId, string userName)
    {
        try
        {
            using var _dbContext = NewContext();
            var order = _dbContext.ORD_Orders.Find(orderId)
                        ?? throw new InvalidOperationException("Order not found.");
            var oldStatus = order.OrderStatus;
            order.DeliveryManId = deliveryManId;
            order.OrderStatus = OrderStatus.OutForDelivery;

            _dbContext.ORD_OrderStatusHistories.Add(new ORD_OrderStatusHistory
            {
                OrderId = orderId,
                FromStatus = oldStatus,
                ToStatus = OrderStatus.OutForDelivery,
                ChangedBy = userName,
                ChangedAt = DateTime.Now,
                Reason = "Delivery man assigned",
                RecordedBy = userName,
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

    #endregion Order
}
