using Restaurant.Domain.MENU;

namespace Restaurant.Web.Models;

/// <summary>Scoped per-circuit basket used by the online customer menu.</summary>
public class CustomerCart
{
    public List<CartLine> Lines { get; } = new();
    public int ItemCount => Lines.Sum(l => l.Quantity);
    public decimal Total => Lines.Sum(l => l.UnitPrice * l.Quantity);

    public void AddProduct(MNU_ProductListDTO product, int quantity, int? sizeId, decimal sizeExtra)
    {
        if (product is null) throw new ArgumentNullException(nameof(product));
        Add(new CartLine
        {
            ProductId = product.Id,
            Name = product.Name,
            UnitPrice = product.Price + sizeExtra,
            Quantity = Math.Max(1, quantity),
            SelectedSizeId = sizeId
        });
    }

    public void AddSetMenu(MNU_SetMenuListDTO setMenu, int quantity)
    {
        if (setMenu is null) throw new ArgumentNullException(nameof(setMenu));
        Add(new CartLine
        {
            SetMenuId = setMenu.Id,
            Name = setMenu.Name,
            UnitPrice = setMenu.Price,
            Quantity = Math.Max(1, quantity)
        });
    }

    public void ChangeQuantity(CartLine line, int quantity)
    {
        if (line is null) throw new ArgumentNullException(nameof(line));
        line.Quantity = Math.Max(1, quantity);
    }

    public void Remove(CartLine line)
    {
        if (line is not null) Lines.Remove(line);
    }

    public void Clear() => Lines.Clear();

    private void Add(CartLine line)
    {
        var existing = Lines.FirstOrDefault(l =>
            l.ProductId == line.ProductId && l.SetMenuId == line.SetMenuId &&
            l.SelectedSizeId == line.SelectedSizeId);
        if (existing is not null) existing.Quantity += line.Quantity;
        else Lines.Add(line);
    }
}

public class CartLine
{
    public int ProductId { get; set; }
    public int SetMenuId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; } = 1;
    public int? SelectedSizeId { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
}
