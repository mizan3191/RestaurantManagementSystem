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

    /// <summary>
    /// Loads a single order with its items and status history, and resolves the
    /// display names the detail page needs (catalogue item names, table label,
    /// customer name/phone, rider name) so the UI never has to show raw ids.
    /// </summary>
    public ORD_Order? GetOrder(int orderId)
    {
        try
        {
            using var _dbContext = NewContext();

            var order = _dbContext.ORD_Orders
                .Include(o => o.Items)
                .Include(o => o.StatusHistories)
                .FirstOrDefault(o => o.Id == orderId);

            if (order is null) return null;

            // ── Catalogue names for every line item ──────────────────────
            var productIds = order.Items
                .Where(i => i.ProductId.HasValue)
                .Select(i => i.ProductId!.Value)
                .Distinct()
                .ToList();

            var setMenuIds = order.Items
                .Where(i => i.SetMenuId.HasValue)
                .Select(i => i.SetMenuId!.Value)
                .Distinct()
                .ToList();

            var productNames = productIds.Count == 0
                ? new Dictionary<int, string>()
                : _dbContext.MNU_Products.AsNoTracking()
                    .Where(p => productIds.Contains(p.Id))
                    .ToDictionary(p => p.Id, p => p.Name);

            var setMenuNames = setMenuIds.Count == 0
                ? new Dictionary<int, string>()
                : _dbContext.MNU_SetMenus.AsNoTracking()
                    .Where(s => setMenuIds.Contains(s.Id))
                    .ToDictionary(s => s.Id, s => s.Name);

            // Sizes and add-ons are stored on the item; resolve their labels in one pass.
            var sizeIds = order.Items
                .Where(i => i.SelectedSizeId.HasValue)
                .Select(i => i.SelectedSizeId!.Value)
                .Distinct()
                .ToList();

            var sizeNames = sizeIds.Count == 0
                ? new Dictionary<int, string>()
                : _dbContext.MNU_ProductSizes.AsNoTracking()
                    .Where(s => sizeIds.Contains(s.Id))
                    .ToDictionary(s => s.Id, s => s.SizeName);

            var addonIds = new List<int>();
            foreach (var item in order.Items)
            {
                foreach (var id in ParseAddonIds(item.SelectedAddonsJson))
                    addonIds.Add(id);
            }
            addonIds = addonIds.Distinct().ToList();

            var addonNames = addonIds.Count == 0
                ? new Dictionary<int, string>()
                : _dbContext.MNU_Addons.AsNoTracking()
                    .Where(a => addonIds.Contains(a.Id))
                    .ToDictionary(a => a.Id, a => a.Name);

            foreach (var item in order.Items)
            {
                item.ItemName =
                    (item.ProductId.HasValue && productNames.TryGetValue(item.ProductId.Value, out var pName)
                        ? pName
                        : item.SetMenuId.HasValue && setMenuNames.TryGetValue(item.SetMenuId.Value, out var sName)
                            ? sName
                            : item.ProductId?.ToString() ?? item.SetMenuId?.ToString() ?? "-");

                if (item.SelectedSizeId.HasValue &&
                    sizeNames.TryGetValue(item.SelectedSizeId.Value, out var szName))
                    item.SizeName = szName;

                var names = ParseAddonIds(item.SelectedAddonsJson)
                    .Where(addonIds.Contains)
                    .Select(id => addonNames.TryGetValue(id, out var n) ? n : id.ToString())
                    .ToList();
                if (names.Count > 0) item.AddonNames = string.Join(", ", names);
            }

            // ── Table, customer and rider labels ─────────────────────────
            if (order.TableId.HasValue)
            {
                var table = _dbContext.ORD_Tables.AsNoTracking()
                    .FirstOrDefault(t => t.Id == order.TableId.Value);
                if (table is not null)
                {
                    order.TableName = table.TableNo;
                    order.TableCapacity = table.Capacity;
                }
            }

            if (!string.IsNullOrWhiteSpace(order.CustomerId))
            {
                var customer = _dbContext.Users.AsNoTracking()
                    .FirstOrDefault(u => u.Id == order.CustomerId);
                if (customer is not null)
                {
                    order.CustomerName = customer.UserName;

                    var profile = _dbContext.CUS_CustomerProfiles.AsNoTracking()
                        .FirstOrDefault(p => p.UserId == customer.Id);
                    if (profile is not null)
                    {
                        order.CustomerPhone = profile.Phone;
                        // Fall back to the live profile address only when the
                        // order did not freeze one at the time of sale.
                        order.DeliveryAddress ??= profile.Address;
                        order.DeliveryLandmark ??= profile.Landmark;
                    }
                }
            }

            if (order.DeliveryManId.HasValue)
            {
                // DLV_DeliveryMen stores the rider's user id, so join through it.
                var rider = (from d in _dbContext.DLV_DeliveryMen.AsNoTracking()
                             join u in _dbContext.Users.AsNoTracking() on d.UserId equals u.Id into riders
                             from u in riders.DefaultIfEmpty()
                             where d.Id == order.DeliveryManId.Value
                             select new { d.UserId, UserName = u != null ? u.UserName : null }).FirstOrDefault();

                if (rider is not null)
                    order.DeliveryManName = rider.UserName ?? rider.UserId;
            }

            // ── Amount already collected ────────────────────────────────
            order.AmountPaid = _dbContext.PAY_Payments.AsNoTracking()
                .Where(p => p.OrderId == orderId)
                .Sum(p => (decimal?)p.Amount) ?? 0m;

            return order;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    /// <summary>
    /// Reads the add-on id list off an item. The column holds a JSON array of
    /// ids, but older rows were written as a comma separated string, so both
    /// shapes are accepted here.
    /// </summary>
    private static IEnumerable<int> ParseAddonIds(string? json) =>
        ORD_Fulfillment.ParseAddonIds(json);

    public int CreateOrder(ORD_Order order, IList<ORD_OrderItem> items, string userName,
        decimal? discountAmount = null, decimal? taxRate = null)
    {
        try
        {
            using var _dbContext = NewContext();
            var now = DateTime.Now;

            if (order.OrderType == OrderType.DineIn && !order.TableId.HasValue)
                throw new InvalidOperationException("Dine-In orders require a table.");
            if (order.OrderType == OrderType.Delivery && string.IsNullOrWhiteSpace(order.CustomerId))
                throw new InvalidOperationException("Delivery orders require a customer.");

            // Online self-pickup: the customer must book a slot and pay in advance.
            if (order.OrderType == OrderType.Parcel && order.PlacedOnline)
            {
                if (!order.PickupTime.HasValue)
                    throw new InvalidOperationException("Please choose a pickup time.");

                var earliest = now.AddMinutes(ORD_Fulfillment.MinimumPickupLeadMinutes);
                var latest = now.AddDays(ORD_Fulfillment.MaxPickupDaysAhead);
                if (order.PickupTime.Value < earliest || order.PickupTime.Value > latest)
                    throw new InvalidOperationException(
                        $"Pickup time must be between {earliest:MMM dd, h:mm tt} and {latest:MMM dd, h:mm tt}.");

                order.PickupCode ??= ORD_Fulfillment.NewPickupCode();
                order.PrepaymentRequired = true;
            }

            // Online delivery: a full address is mandatory before the order can be placed.
            if (order.OrderType == OrderType.Delivery && order.PlacedOnline
                && string.IsNullOrWhiteSpace(order.DeliveryAddress))
                throw new InvalidOperationException("Delivery address is required.");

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
            var changedAt = DateTime.Now;
            order.OrderStatus = newStatus;

            if (newStatus == OrderStatus.Ready)
            {
                order.ReadyAt ??= changedAt;

                // Start the pickup hold window the moment the food is ready.
                if (order.OrderType == OrderType.Parcel)
                    order.PickupDeadline ??= ORD_Fulfillment.PickupDeadlineFrom(order.ReadyAt.Value);
            }

            _dbContext.ORD_OrderStatusHistories.Add(new ORD_OrderStatusHistory
            {
                OrderId = orderId,
                FromStatus = oldStatus,
                ToStatus = newStatus,
                ChangedBy = userName,
                ChangedAt = changedAt,
                Reason = reason,
                RecordedBy = userName,
                RecordedOn = changedAt
            });

            _dbContext.ADM_AuditLogs.Add(new Domain.ADM.ADM_AuditLog
            {
                EntityName = nameof(ORD_Order),
                EntityId = orderId.ToString(),
                Action = "StatusChanged",
                OldValues = oldStatus.ToString(),
                NewValues = newStatus.ToString(),
                UserId = userName,
                Timestamp = changedAt,
                RecordedOn = changedAt,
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

            // Self-pickup orders are collected at the counter - never hand them to a rider,
            // even if they were mis-typed as Delivery but carry a pickup time.
            if (order.OrderType == OrderType.Parcel || order.PickupTime.HasValue)
                throw new InvalidOperationException(
                    "This is a self-pickup order. It is collected at the counter and cannot be assigned to a delivery man.");

            if (order.OrderType != OrderType.Delivery)
                throw new InvalidOperationException("Only delivery orders can be assigned to a delivery man.");

            if (order.OrderStatus is OrderStatus.Cancelled or OrderStatus.Completed or OrderStatus.Delivered)
                throw new InvalidOperationException(
                    $"Cannot assign a {order.OrderStatus} order. Reopen it first.");

            var man = _dbContext.DLV_DeliveryMen.Find(deliveryManId)
                      ?? throw new InvalidOperationException("Delivery man not found.");

            if (!man.IsActive)
                throw new InvalidOperationException("This delivery man is inactive.");

            if (order.DeliveryManId == deliveryManId)
                return true; // already assigned to this rider — nothing to write

            var oldStatus = order.OrderStatus;
            var changedAt = DateTime.Now;
            var isReassignment = order.DeliveryManId.HasValue;

            order.DeliveryManId = deliveryManId;

            // Assigning a Ready order dispatches it. Any other status is kept as-is so the
            // dispatcher does not accidentally skip the kitchen workflow.
            var newStatus = oldStatus == OrderStatus.Ready ? OrderStatus.OutForDelivery : oldStatus;
            order.OrderStatus = newStatus;

            // Single history row — the caller must NOT call UpdateOrderStatus afterwards.
            _dbContext.ORD_OrderStatusHistories.Add(new ORD_OrderStatusHistory
            {
                OrderId = orderId,
                FromStatus = oldStatus,
                ToStatus = newStatus,
                ChangedBy = userName,
                ChangedAt = changedAt,
                Reason = isReassignment ? "Delivery man reassigned" : "Delivery man assigned",
                RecordedBy = userName,
                RecordedOn = changedAt
            });

            _dbContext.ADM_AuditLogs.Add(new Domain.ADM.ADM_AuditLog
            {
                EntityName = nameof(ORD_Order),
                EntityId = orderId.ToString(),
                Action = isReassignment ? "DeliveryManReassigned" : "DeliveryManAssigned",
                OldValues = isReassignment ? order.DeliveryManId?.ToString() : null,
                NewValues = deliveryManId.ToString(),
                UserId = userName,
                Timestamp = changedAt,
                RecordedOn = changedAt,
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

    public bool UnassignDeliveryMan(int orderId, string userName, string? reason = null)
    {
        try
        {
            using var _dbContext = NewContext();
            var order = _dbContext.ORD_Orders.Find(orderId)
                        ?? throw new InvalidOperationException("Order not found.");

            if (!order.DeliveryManId.HasValue)
                return false;

            if (order.OrderStatus == OrderStatus.Delivered)
                throw new InvalidOperationException("A delivered order cannot be unassigned.");

            var previousManId = order.DeliveryManId.Value;
            var oldStatus = order.OrderStatus;
            var changedAt = DateTime.Now;

            order.DeliveryManId = null;

            // Hand the order back to the dispatch pool so it reappears on the Delivery Board.
            var newStatus = oldStatus == OrderStatus.OutForDelivery ? OrderStatus.Ready : oldStatus;
            order.OrderStatus = newStatus;

            _dbContext.ORD_OrderStatusHistories.Add(new ORD_OrderStatusHistory
            {
                OrderId = orderId,
                FromStatus = oldStatus,
                ToStatus = newStatus,
                ChangedBy = userName,
                ChangedAt = changedAt,
                Reason = reason ?? "Delivery man unassigned",
                RecordedBy = userName,
                RecordedOn = changedAt
            });

            _dbContext.ADM_AuditLogs.Add(new Domain.ADM.ADM_AuditLog
            {
                EntityName = nameof(ORD_Order),
                EntityId = orderId.ToString(),
                Action = "DeliveryManUnassigned",
                OldValues = previousManId.ToString(),
                NewValues = null,
                UserId = userName,
                Timestamp = changedAt,
                RecordedOn = changedAt,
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

    #endregion Order
}
