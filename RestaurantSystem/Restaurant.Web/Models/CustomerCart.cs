using Restaurant.Domain.MENU;

namespace Restaurant.Web.Models;

/// <summary>Scoped per-circuit basket used by the online customer menu and landing quick-add.</summary>
public class CustomerCart
{
    private bool m_Hydrated;

    public event Action? OnChange;

    public List<CartLine> Lines { get; } = new();
    public int ItemCount => Lines.Sum(l => l.Quantity);
    public decimal Total => Lines.Sum(l => l.UnitPrice * l.Quantity);
    public bool IsHydrated => m_Hydrated;

    public void Hydrate(IEnumerable<CartLine>? storedLines)
    {
        if (m_Hydrated) return;
        m_Hydrated = true;
        if (storedLines is null) return;

        foreach (var line in storedLines)
        {
            if (line.Quantity <= 0 || (line.ProductId <= 0 && line.SetMenuId <= 0))
                continue;
            Add(new CartLine
            {
                ProductId = line.ProductId,
                SetMenuId = line.SetMenuId,
                Name = line.Name,
                UnitPrice = line.UnitPrice,
                Quantity = line.Quantity,
                SelectedSizeId = line.SelectedSizeId
            }, notify: false);
        }
        NotifyChanged();
    }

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
        NotifyChanged();
    }

    public void Remove(CartLine line)
    {
        if (line is not null && Lines.Remove(line))
            NotifyChanged();
    }

    public void Clear()
    {
        Lines.Clear();
        NotifyChanged();
    }

    private void Add(CartLine line, bool notify = true)
    {
        var existing = Lines.FirstOrDefault(l =>
            l.ProductId == line.ProductId && l.SetMenuId == line.SetMenuId &&
            l.SelectedSizeId == line.SelectedSizeId);
        if (existing is not null) existing.Quantity += line.Quantity;
        else Lines.Add(line);

        if (notify)
            NotifyChanged();
    }

    private void NotifyChanged() => OnChange?.Invoke();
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
