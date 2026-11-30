using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;
using Restaurant.Web.Models;

namespace Restaurant.Web.Pages.CUS;

public partial class CUSMenu(IMNUCatalog catalog, CustomerCart cart, IDbLogger logger) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly CustomerCart m_Cart = cart;
    private readonly IDbLogger m_Log = logger;

    public IList<MNU_ProductListDTO> Products { get; set; } = new List<MNU_ProductListDTO>();
    public IList<MNU_SetMenuListDTO> SetMenus { get; set; } = new List<MNU_SetMenuListDTO>();
    public Dictionary<int, IList<MNU_ProductSize>> SizeOptions { get; set; } = new();
    public Dictionary<int, int> SelectedSizes { get; } = new();
    public CustomerCart Cart => m_Cart;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            Products = (await Task.Run(() => m_Catalog.GetAllProducts()))
                .Where(p => p.IsActive).ToList();
            SetMenus = (await Task.Run(() => m_Catalog.GetAllSetMenus()))
                .Where(s => s.IsActive).ToList();

            // One sequential query: parallel Task.Run calls would share the scoped DbContext.
            var allSizes = await Task.Run(() => m_Catalog.GetAllProductSizes());
            foreach (var group in allSizes.Where(s => s.IsActive).GroupBy(s => s.ProductId))
                SizeOptions[group.Key] = group.ToList();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }

    private async Task OnSizeChanged(int productId, ChangeEventArgs args)
    {
        try
        {
            int.TryParse(args.Value?.ToString(), out var sizeId);
            SelectedSizes[productId] = sizeId;
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }

    private async Task AddProduct(MNU_ProductListDTO product)
    {
        try
        {
            var sizeId = SelectedSizes.GetValueOrDefault(product.Id);
            var extra = sizeId > 0
                ? SizeOptions.GetValueOrDefault(product.Id)?.FirstOrDefault(s => s.Id == sizeId)?.AdditionalPrice ?? 0m
                : 0m;
            m_Cart.AddProduct(product, 1, sizeId > 0 ? sizeId : null, extra);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }

    private async Task AddSetMenu(MNU_SetMenuListDTO setMenu)
    {
        try { m_Cart.AddSetMenu(setMenu, 1); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }
}
