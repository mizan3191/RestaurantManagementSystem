using Restaurant.Domain.ORD;

namespace Restaurant.Domain.DLV;

/// <summary>
/// Shared dispatch rules for the Delivery Board. Keeping them here (instead of inside the
/// Blazor page) means the same rules can be unit-tested and reused by the rider app later.
/// </summary>
public static class DLV_Dispatch
{
    /// <summary>
    /// Statuses that still occupy a rider. Once an order reaches one of these it no longer
    /// counts towards the rider's load.
    /// </summary>
    public static readonly OrderStatus[] CompletedStatuses =
    {
        OrderStatus.Delivered, OrderStatus.Completed, OrderStatus.Cancelled
    };

    /// <summary>Statuses a dispatcher can move an assigned order to from the board.</summary>
    public static readonly OrderStatus[] AllowedStatusChanges =
    {
        OrderStatus.OutForDelivery, OrderStatus.Delivered, OrderStatus.Completed
    };

    /// <summary>True when the order is a delivery that can still be handed to a rider.</summary>
    public static bool CanBeAssigned(string? orderType, string? orderStatus)
    {
        if (!Enum.TryParse<OrderType>(orderType, ignoreCase: true, out var type) || type != OrderType.Delivery)
            return false;

        if (!Enum.TryParse<OrderStatus>(orderStatus, ignoreCase: true, out var status))
            return false;

        return status is not (OrderStatus.Delivered or OrderStatus.Completed or OrderStatus.Cancelled);
    }

    /// <summary>True when the order is a delivery waiting for a rider (no rider, not finished).</summary>
    public static bool NeedsRider(ORD_OrderListDTO order) =>
        order.DeliveryManId is null && CanBeAssigned(order.OrderType, order.OrderStatus);

    /// <summary>
    /// A rider may be offered for assignment when they are active. Unavailable riders stay in
    /// the list (greyed out) so the dispatcher can see who is on break instead of wondering
    /// why someone is missing.
    /// </summary>
    public static bool IsSelectable(DLV_DeliveryManListDTO rider) => rider.IsAvailable;

    /// <summary>Human-readable reason why an order is still waiting for dispatch.</summary>
    public static string WaitingReason(string? orderStatus) => orderStatus switch
    {
        "Pending"    => "Not confirmed by the kitchen yet.",
        "Confirmed"  => "Kitchen accepted — cooking not started.",
        "Preparing"  => "Food is being prepared.",
        "Ready"      => "Ready — waiting for a delivery man.",
        "OutForDelivery" => "Already out for delivery.",
        _            => "Waiting for dispatch."
    };
}
