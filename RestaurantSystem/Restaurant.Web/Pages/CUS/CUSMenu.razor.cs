using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;
using Restaurant.Web.Models;

namespace Restaurant.Web.Pages.CUS;

public partial class CUSMenu(
    IMNUCatalog catalog,
    CustomerCart cart,
    IDbLogger logger,
    AuthenticationStateProvider authState,
    NavigationManager navigation) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly CustomerCart m_Cart = cart;
    private readonly IDbLogger m_Log = logger;
    private readonly AuthenticationStateProvider m_AuthState = authState;
    private readonly NavigationManager m_Navigation = navigation;

    private readonly Dictionary<int, int> m_VisibleCount = new();
    private int m_ActiveCategoryId;

    public IList<MNU_Category> Categories { get; set; } = new List<MNU_Category>();
    public IList<MNU_ProductListDTO> Products { get; set; } = new List<MNU_ProductListDTO>();
    public IList<MNU_SetMenuListDTO> SetMenus { get; set; } = new List<MNU_SetMenuListDTO>();
    public Dictionary<int, IList<MNU_ProductSize>> SizeOptions { get; set; } = new();
    public Dictionary<int, int> SelectedSizes { get; } = new();
    public CustomerCart Cart => m_Cart;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            Categories = (await Task.Run(() => m_Catalog.GetAllCategories()))
                .Where(c => c.IsActive)
                .OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
                .ToList();

            Products = (await Task.Run(() => m_Catalog.GetAllProducts()))
                .Where(p => p.IsActive).ToList();
            SetMenus = (await Task.Run(() => m_Catalog.GetAllSetMenus()))
                .Where(s => s.IsActive).ToList();

            // One sequential query: parallel Task.Run calls would share the scoped DbContext.
            var allSizes = await Task.Run(() => m_Catalog.GetAllProductSizes());
            foreach (var group in allSizes.Where(s => s.IsActive).GroupBy(s => s.ProductId))
                SizeOptions[group.Key] = group.ToList();

            foreach (var cat in Categories)
                m_VisibleCount[cat.Id] = 6;
            m_VisibleCount[-1] = 6;
            m_ActiveCategoryId = Categories.FirstOrDefault()?.Id ?? -1;
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private static string CategorySectionId(int categoryId) =>
        categoryId == -1 ? "cat-combo" : $"cat-{categoryId}";

    private async Task ScrollToCategoryAsync(int categoryId)
    {
        m_ActiveCategoryId = categoryId;
        await JS.InvokeVoidAsync("rmsScrollTo", CategorySectionId(categoryId));
    }

    private void ShowMore(int categoryId, int total)
    {
        var current = m_VisibleCount.GetValueOrDefault(categoryId, 6);
        m_VisibleCount[categoryId] = Math.Min(current + 6, total);
    }

    private Task OnSizeChanged(int productId, ChangeEventArgs args)
    {
        try
        {
            int.TryParse(args.Value?.ToString(), out var sizeId);
            SelectedSizes[productId] = sizeId;
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry("menu", ex.ToString(), CurrentPath);
            throw;
        }

        return Task.CompletedTask;
    }

    private async Task AddProduct(MNU_ProductListDTO product)
    {
        if (!await EnsureCanOrderAsync()) return;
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
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task AddSetMenu(MNU_SetMenuListDTO setMenu)
    {
        if (!await EnsureCanOrderAsync()) return;
        try { m_Cart.AddSetMenu(setMenu, 1); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task<bool> EnsureCanOrderAsync()
    {
        var state = await m_AuthState.GetAuthenticationStateAsync();
        if (state.User?.Identity?.IsAuthenticated == true)
            return true;

        var returnUrl = Uri.EscapeDataString("/CUS/Menu");
        m_Navigation.NavigateTo($"{Navigator.Login}?returnUrl={returnUrl}", forceLoad: true);
        return false;
    }
}
