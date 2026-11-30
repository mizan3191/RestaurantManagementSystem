using FluentAssertions;
using Moq;
using Restaurant.Common;
using Restaurant.Domain;
using Restaurant.Domain.MENU;
using Restaurant.Domain.ORD;
using Restaurant.Web.Validators;

namespace Restaurant.Tests;

public class ValidatorTests
{
    [Fact]
    public void ProductValidator_RejectsEmptyName()
    {
        var validator = new ProductEditValidator();
        var product = new MNU_Product { Name = string.Empty, Price = 10m, CategoryId = 1 };

        var result = validator.Validate(product);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(MNU_Product.Name));
    }

    [Fact]
    public void ProductValidator_AcceptsValidProduct()
    {
        var validator = new ProductEditValidator();
        var product = new MNU_Product { Name = "Coffee", Price = 120m, CategoryId = 1 };

        validator.Validate(product).IsValid.Should().BeTrue();
    }

    [Fact]
    public void OrderValidator_RequiresTableForDineIn()
    {
        var validator = new OrderNewValidator();
        var order = new ORD_Order { OrderType = OrderType.DineIn };

        var result = validator.Validate(order);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(ORD_Order.TableId));
    }

    [Fact]
    public void TimeZoneUtility_DateTimeNowString_HasExpectedFormat()
    {
        TimeZoneUtility.DateTimeNowString.Should().MatchRegex(@"^\d{8}-\d{6}$");
    }

    [Fact]
    public void DbLogger_CanBeMockedForPageTests()
    {
        var logger = new Mock<IDbLogger>();

        logger.Object.CriticalEntry("cashier@rms.local", "boom");

        logger.Verify(l => l.CriticalEntry("cashier@rms.local", "boom"), Times.Once);
    }
}
