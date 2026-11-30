using FluentAssertions;
using Restaurant.Domain.MENU;
using Restaurant.Web.Models;

namespace Restaurant.Tests;

public class CartTests
{
    private static readonly MNU_ProductListDTO Coffee = new()
    {
        Id = 1, Name = "Coffee", Price = 120m, CategoryName = "Beverages", IsActive = true
    };

    private static readonly MNU_SetMenuListDTO Combo = new()
    {
        Id = 7, Name = "Breakfast Combo", Price = 350m, ItemCount = 3, IsActive = true
    };

    [Fact]
    public void AddProduct_MergesSameProductAndSize()
    {
        var cart = new CustomerCart();

        cart.AddProduct(Coffee, 1, 2, 20m);
        cart.AddProduct(Coffee, 2, 2, 20m);

        cart.Lines.Should().HaveCount(1);
        cart.ItemCount.Should().Be(3);
        cart.Total.Should().Be(420m);
        cart.Lines[0].SelectedSizeId.Should().Be(2);
    }

    [Fact]
    public void AddProduct_DifferentSizeCreatesSeparateLine()
    {
        var cart = new CustomerCart();

        cart.AddProduct(Coffee, 1, 1, 0m);
        cart.AddProduct(Coffee, 1, 2, 20m);

        cart.Lines.Should().HaveCount(2);
        cart.Total.Should().Be(260m);
    }

    [Fact]
    public void AddSetMenu_AndClear_ResetsCart()
    {
        var cart = new CustomerCart();

        cart.AddSetMenu(Combo, 2);
        cart.Lines[0].LineTotal.Should().Be(700m);

        cart.Clear();
        cart.ItemCount.Should().Be(0);
        cart.Total.Should().Be(0m);
    }

    [Fact]
    public void ChangeQuantity_NeverFallsBelowOne()
    {
        var cart = new CustomerCart();
        cart.AddProduct(Coffee, 1, null, 0m);

        cart.ChangeQuantity(cart.Lines[0], -5);

        cart.Lines[0].Quantity.Should().Be(1);
    }
}
