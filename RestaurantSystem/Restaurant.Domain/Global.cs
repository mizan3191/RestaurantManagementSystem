namespace Restaurant.Domain;

/// <summary>Common audit contract. Every persisted entity carries these fields.</summary>
public interface IRecordedEntity
{
    int Id { get; set; }
    string? RecordedBy { get; set; }
    DateTime RecordedOn { get; set; }
    bool IsActive { get; set; }
}

public enum OrderType
{
    DineIn = 1,
    Parcel = 2,
    Delivery = 3
}

public enum OrderStatus
{
    Pending = 1,
    Confirmed = 2,
    Preparing = 3,
    Ready = 4,
    OutForDelivery = 5,
    Delivered = 6,
    Completed = 7,
    Cancelled = 8
}

public enum PaymentStatus
{
    Unpaid = 1,
    Partial = 2,
    Paid = 3,
    Refunded = 4
}

public enum PaymentMethod
{
    Cash = 1,
    Card = 2,
    Online = 3,
    Split = 4
}

public enum DiscountType
{
    Percentage = 1,
    Fixed = 2
}

public enum DiscountScope
{
    Order = 1,
    Product = 2,
    SetMenu = 3
}
