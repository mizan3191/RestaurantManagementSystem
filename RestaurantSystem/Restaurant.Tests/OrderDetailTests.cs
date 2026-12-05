using FluentAssertions;
using Restaurant.Domain;
using Restaurant.Domain.ORD;

namespace Restaurant.Tests;

/// <summary>
/// Covers the read-side rules the Order Detail page depends on: parsing the
/// add-on id list stored on an order item, and the money arithmetic behind
/// the "Balance Due" figure.
/// </summary>
public class OrderDetailTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ParseAddonIds_BlankInput_ReturnsNothing(string? json) =>
        ORD_Fulfillment.ParseAddonIds(json).Should().BeEmpty();

    [Fact]
    public void ParseAddonIds_JsonArray_ReturnsIds() =>
        ORD_Fulfillment.ParseAddonIds("[3,7,11]").Should().Equal(3, 7, 11);

    [Fact]
    public void ParseAddonIds_LegacyCommaSeparated_ReturnsIds() =>
        ORD_Fulfillment.ParseAddonIds("3,7,11").Should().Equal(3, 7, 11);

    [Fact]
    public void ParseAddonIds_SingleValue_ReturnsOneId() =>
        ORD_Fulfillment.ParseAddonIds("[5]").Should().Equal(5);

    [Fact]
    public void ParseAddonIds_IgnoresNonNumericAndNonPositiveEntries() =>
        ORD_Fulfillment.ParseAddonIds("[3,abc,0,-2,7]").Should().Equal(3, 7);

    [Fact]
    public void ParseAddonIds_TrimsWhitespaceAroundEntries() =>
        ORD_Fulfillment.ParseAddonIds("[ 3 , 7 ]").Should().Equal(3, 7);

    [Fact]
    public void BalanceDue_IsTotalMinusPaid() =>
        new ORD_Order { TotalAmount = 262.50m, AmountPaid = 100m }
            .BalanceDue.Should().Be(162.50m);

    [Fact]
    public void BalanceDue_ZeroWhenFullyPaid() =>
        new ORD_Order { TotalAmount = 262.50m, AmountPaid = 262.50m }
            .BalanceDue.Should().Be(0m);

    [Fact]
    public void BalanceDue_NeverGoesNegativeOnOverpayment() =>
        new ORD_Order { TotalAmount = 100m, AmountPaid = 120m }
            .BalanceDue.Should().Be(0m);
}
