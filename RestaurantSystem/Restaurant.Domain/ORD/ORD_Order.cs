using System.ComponentModel.DataAnnotations.Schema;
using Restaurant.Domain;

namespace Restaurant.Domain.ORD;

public class ORD_Table : IRecordedEntity
{
    public int Id { get; set; }
    public string TableNo { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public bool IsOccupied { get; set; }
    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }
}

public class ORD_Order : IRecordedEntity
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public OrderType OrderType { get; set; }
    public OrderStatus OrderStatus { get; set; } = OrderStatus.Pending;
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Unpaid;

    public int? TableId { get; set; }
    public string? CustomerId { get; set; }
    public int? DeliveryManId { get; set; }

    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Notes { get; set; }
    public string? CreatedByUserId { get; set; }

    // Fulfilment snapshot. Parcel orders are self-pickup; Delivery orders use
    // the address/phone fields below so the receipt remains stable even if the
    // customer updates their saved profile later.
    public DateTime? PickupTime { get; set; }
    public string? PickupCode { get; set; }
    public string? DeliveryAddress { get; set; }
    public string? DeliveryPhone { get; set; }
    public string? DeliveryLandmark { get; set; }
    public DateTime? ReadyAt { get; set; }
    public DateTime? PickupDeadline { get; set; }
    public bool PrepaymentRequired { get; set; }
    public bool PlacedOnline { get; set; }

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }

    public ICollection<ORD_OrderItem> Items { get; set; } = new List<ORD_OrderItem>();
    public ICollection<ORD_OrderStatusHistory> StatusHistories { get; set; } = new List<ORD_OrderStatusHistory>();

    // ── Display-only fields (not mapped to the ORD_Orders table) ─────────
    // These are filled in by ORDOrderManager.GetOrder so the detail page can
    // show real names instead of raw foreign keys.

    /// <summary>Table label for dine-in orders (e.g. "Rajinoi Ghonda").</summary>
    [NotMapped] public string? TableName { get; set; }

    /// <summary>Seating capacity of the table, for dine-in orders.</summary>
    [NotMapped] public int? TableCapacity { get; set; }

    /// <summary>Customer display name for delivery / pickup orders.</summary>
    [NotMapped] public string? CustomerName { get; set; }

    /// <summary>Customer phone number, when known.</summary>
    [NotMapped] public string? CustomerPhone { get; set; }

    /// <summary>Rider display name once a delivery man has been assigned.</summary>
    [NotMapped] public string? DeliveryManName { get; set; }

    /// <summary>Total amount already collected against this order.</summary>
    [NotMapped] public decimal AmountPaid { get; set; }

    /// <summary>Amount still outstanding on this order.</summary>
    [NotMapped] public decimal BalanceDue => Math.Max(0m, TotalAmount - AmountPaid);
}

public class ORD_OrderItem : IRecordedEntity
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int? ProductId { get; set; }
    public int? SetMenuId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public int? SelectedSizeId { get; set; }
    public string? SelectedAddonsJson { get; set; }
    public decimal ItemDiscountAmount { get; set; }
    public decimal LineTotal { get; set; }
    public string? KitchenNote { get; set; }

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }

    public ORD_Order? Order { get; set; }

    /// <summary>
    /// Display name of the ordered product or set menu, resolved when the order
    /// is loaded. Falls back to the raw id when the catalogue row is gone.
    /// </summary>
    [NotMapped] public string ItemName { get; set; } = string.Empty;

    /// <summary>Selected size name (e.g. "Large"), when the item had one.</summary>
    [NotMapped] public string? SizeName { get; set; }

    /// <summary>Chosen add-ons, comma separated, when the item had any.</summary>
    [NotMapped] public string? AddonNames { get; set; }
}

public class ORD_OrderStatusHistory : IRecordedEntity
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public OrderStatus FromStatus { get; set; }
    public OrderStatus ToStatus { get; set; }
    public string? ChangedBy { get; set; }
    public DateTime ChangedAt { get; set; }
    public string? Reason { get; set; }

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }

    public ORD_Order? Order { get; set; }
}

public class ORD_OrderListDTO
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string OrderType { get; set; } = string.Empty;
    public string OrderStatus { get; set; } = string.Empty;
    public string PaymentStatus { get; set; } = string.Empty;
    public string? TableNo { get; set; }
    public string? CustomerName { get; set; }
    public bool IsOnlineOrder { get; set; }
    public bool PlacedOnline { get; set; }
    public decimal TotalAmount { get; set; }
    public DateTime RecordedOn { get; set; }
    public DateTime? PickupTime { get; set; }
    public DateTime? ReadyAt { get; set; }
    public DateTime? PickupDeadline { get; set; }
    public bool PrepaymentRequired { get; set; }

    /// <summary>Rider currently holding the order, if any (Delivery Board only).</summary>
    public int? DeliveryManId { get; set; }

    /// <summary>Rider display name, resolved when the list is loaded.</summary>
    public string? DeliveryManName { get; set; }

    public string? DeliveryAddress { get; set; }
    public string? DeliveryPhone { get; set; }
    public string? DeliveryLandmark { get; set; }
}
