using FluentAssertions;
using Restaurant.Domain.ORD;

namespace Restaurant.Tests;

/// <summary>
/// Covers <see cref="ORD_Pricing"/> — the arithmetic behind every order total, including the
/// per-line discount allocation that a receipt prints.
/// </summary>
public class PricingTests
{
    [Fact]
    public void AllocateDiscount_SplitsAcrossLinesInOrder()
    {
        var shares = ORD_Pricing.AllocateDiscount([100m, 50m], 120m);

        shares.Should().Equal(100m, 20m);
        shares.Sum().Should().Be(120m);
    }

    [Fact]
    public void AllocateDiscount_NeverExceedsTheLastLineGross()
    {
        // Regression: the old code dumped the whole remainder on the last line, which could
        // make that line's total negative.
        var shares = ORD_Pricing.AllocateDiscount([100m, 50m], 140m);

        shares.Should().Equal(100m, 40m);
        shares[1].Should().BeLessThanOrEqualTo(50m);
    }

    [Fact]
    public void AllocateDiscount_ZeroDiscount_ReturnsZeros() =>
        ORD_Pricing.AllocateDiscount([10m, 20m], 0m).Should().Equal(0m, 0m);

    [Fact]
    public void AllocateDiscount_DiscountLargerThanBill_StopsAtBill()
    {
        var shares = ORD_Pricing.AllocateDiscount([30m, 20m], 999m);

        shares.Should().Equal(30m, 20m);
        shares.Sum().Should().Be(50m);
    }

    [Fact]
    public void AllocateDiscount_SingleLine_TakesOnlyItsOwnGross() =>
        ORD_Pricing.AllocateDiscount([75m], 90m).Should().Equal(75m);

    [Fact]
    public void LineTotal_AfterAllocation_IsNeverNegative()
    {
        decimal[] grosses = [100m, 50m];
        var shares = ORD_Pricing.AllocateDiscount(grosses, 120m);

        for (var i = 0; i < grosses.Length; i++)
            (grosses[i] - shares[i]).Should().BeGreaterThanOrEqualTo(0m);
    }

    [Fact]
    public void Tax_IsAppliedToTheDiscountedSubtotal() =>
        ORD_Pricing.Tax(subTotal: 200m, discount: 20m, taxRate: 0.05m).Should().Be(9m);

    [Fact]
    public void Total_IsSubtotalMinusDiscountPlusTax() =>
        ORD_Pricing.Total(subTotal: 200m, discount: 20m, taxRate: 0.05m).Should().Be(189m);

    [Fact]
    public void ValidateDiscount_RejectsNegative() =>
        FluentActions.Invoking(() => ORD_Pricing.ValidateDiscount(-1m, 100m))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("Discount cannot be negative.");

    [Fact]
    public void ValidateDiscount_RejectsAboveSubtotal() =>
        FluentActions.Invoking(() => ORD_Pricing.ValidateDiscount(101m, 100m))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("Discount cannot exceed the subtotal.");

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void ValidateTaxRate_RejectsOutOfRange(double rate) =>
        FluentActions.Invoking(() => ORD_Pricing.ValidateTaxRate((decimal)rate))
            .Should().Throw<InvalidOperationException>();

    [Fact]
    public void DefaultTaxRate_IsFivePercent() => ORD_Pricing.DefaultTaxRate.Should().Be(0.05m);
}
