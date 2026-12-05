using FluentAssertions;
using Restaurant.Domain;
using Restaurant.Domain.DLV;
using Restaurant.Domain.ORD;

namespace Restaurant.Tests;

public class DispatchTests
{
    private static DLV_DeliveryManListDTO Rider(bool available = true, int load = 0) => new()
    {
        Id = 1, UserId = "u-1", DisplayName = "Karim", VehicleType = "Bike",
        IsAvailable = available, ActiveOrderCount = load
    };

    private static ORD_OrderListDTO Order(string status = "Ready", int? riderId = null,
        string type = "Delivery") => new()
    {
        Id = 1, OrderNumber = "ORD-20261205-0001", OrderType = type, OrderStatus = status,
        PaymentStatus = "Unpaid", DeliveryManId = riderId, TotalAmount = 500m
    };

    [Theory]
    [InlineData("Pending")]
    [InlineData("Confirmed")]
    [InlineData("Preparing")]
    [InlineData("Ready")]
    [InlineData("OutForDelivery")]
    public void CanBeAssigned_AllowsUnfinishedDeliveryOrders(string status) =>
        DLV_Dispatch.CanBeAssigned("Delivery", status).Should().BeTrue();

    [Theory]
    [InlineData("Delivered")]
    [InlineData("Completed")]
    [InlineData("Cancelled")]
    public void CanBeAssigned_RejectsFinishedOrders(string status) =>
        DLV_Dispatch.CanBeAssigned("Delivery", status).Should().BeFalse();

    [Theory]
    [InlineData("DineIn")]
    [InlineData("Parcel")]
    public void CanBeAssigned_RejectsNonDeliveryOrders(string type) =>
        DLV_Dispatch.CanBeAssigned(type, "Ready").Should().BeFalse();

    [Fact]
    public void NeedsRider_IsFalseOnceSomeoneIsAssigned() =>
        DLV_Dispatch.NeedsRider(Order("Ready", riderId: 4)).Should().BeFalse();

    [Fact]
    public void NeedsRider_IsTrueForUnassignedReadyOrder() =>
        DLV_Dispatch.NeedsRider(Order("Ready")).Should().BeTrue();

    [Fact]
    public void IsIdle_RequiresAvailableAndNoLoad()
    {
        Rider(available: true, load: 0).IsIdle.Should().BeTrue();
        Rider(available: true, load: 2).IsIdle.Should().BeFalse();
        Rider(available: false, load: 0).IsIdle.Should().BeFalse();
    }

    [Fact]
    public void LoadLabel_ShowsActiveCount()
    {
        Rider(load: 0).LoadLabel.Should().Be("Karim (Bike)");
        Rider(load: 3).LoadLabel.Should().Be("Karim (Bike · 3 active)");
    }

    [Fact]
    public void WaitingReason_ExplainsKitchenStatuses()
    {
        DLV_Dispatch.WaitingReason("Preparing").Should().Contain("prepared");
        DLV_Dispatch.WaitingReason("Ready").Should().Contain("waiting for a delivery man");
        DLV_Dispatch.WaitingReason(null).Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void AllowedStatusChanges_DoNotExposeCancelled()
    {
        // The board must not let a dispatcher cancel a delivery silently.
        DLV_Dispatch.AllowedStatusChanges.Should().NotContain(OrderStatus.Cancelled);
        DLV_Dispatch.AllowedStatusChanges.Should().Contain(OrderStatus.Delivered);
    }
}
