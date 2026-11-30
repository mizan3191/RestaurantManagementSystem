using FluentAssertions;
using Restaurant.Domain;
using Restaurant.Domain.ORD;
using Restaurant.Domain.PAY;
using Restaurant.Web.Models;

namespace Restaurant.Tests;

public class InvoiceTests
{
    private static ORD_Order Order(decimal total) => new()
    {
        OrderNumber = "ORD-26001",
        OrderType = OrderType.DineIn,
        OrderStatus = OrderStatus.Completed,
        SubTotal = total,
        TaxAmount = 0m,
        TotalAmount = total,
        RecordedOn = new DateTime(2026, 11, 29, 13, 30, 0)
    };

    private static PAY_PaymentListDTO Payment(decimal amount) => new()
    {
        Id = 1,
        OrderId = 1,
        OrderNumber = "ORD-26001",
        Amount = amount,
        PaymentMethod = "Cash",
        PaidAt = new DateTime(2026, 11, 29, 13, 35, 0)
    };

    [Fact]
    public void NoPayments_ShowsUnpaidAndFullDue()
    {
        var invoice = new InvoiceModel { Order = Order(1000m) };

        invoice.PaidAmount.Should().Be(0m);
        invoice.DueAmount.Should().Be(1000m);
        invoice.PaymentStatusLabel.Should().Be("UNPAID");
    }

    [Fact]
    public void PartialPayment_ShowsPartialAndRemainingDue()
    {
        var invoice = new InvoiceModel { Order = Order(1000m), Payments = new List<PAY_PaymentListDTO> { Payment(400m) } };

        invoice.PaidAmount.Should().Be(400m);
        invoice.DueAmount.Should().Be(600m);
        invoice.PaymentStatusLabel.Should().Be("PARTIAL");
    }

    [Fact]
    public void FullPayment_ShowsPaidWithNoDue()
    {
        var invoice = new InvoiceModel { Order = Order(1000m), Payments = new List<PAY_PaymentListDTO> { Payment(1000m) } };

        invoice.DueAmount.Should().Be(0m);
        invoice.ChangeAmount.Should().Be(0m);
        invoice.PaymentStatusLabel.Should().Be("PAID");
    }

    [Fact]
    public void OverPayment_ShowsChangeAmount()
    {
        var invoice = new InvoiceModel
        {
            Order = Order(1000m),
            Payments = new List<PAY_PaymentListDTO> { Payment(1200m) }
        };

        invoice.PaidAmount.Should().Be(1200m);
        invoice.DueAmount.Should().Be(0m);
        invoice.ChangeAmount.Should().Be(200m);
        invoice.PaymentStatusLabel.Should().Be("PAID");
    }
}
