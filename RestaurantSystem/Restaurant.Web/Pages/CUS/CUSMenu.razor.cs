using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;
using Restaurant.Web.Models;

namespace Restaurant.Web.Pages.CUS;

public partial class CUSMenu(
    IMNUCatalog catalog,
    CustomerCart cart,
    IDbLogger logger) : SecurityPage, IDisposable
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly CustomerCart m_Cart = cart;
    private readonly IDbLogger m_Log = logger;

    private readonly Dictionary<int, int> m_VisibleCount = new();
    private int m_ActiveCategoryId;
    private string? m_ToastMessage;

    private static readonly string[] s_MenuImages =
    [
        "/images/landing/gift-cards.jpg",
        "https://images.unsplash.com/photo-1599974579688-8dbdd335c77f?auto=format&fit=crop&w=900&q=80",
        "https://images.unsplash.com/photo-1464219222984-216ebffaaf85?auto=format&fit=crop&w=900&q=80",
        "https://images.unsplash.com/photo-1636552551853-e1e621817222?auto=format&fit=crop&w=900&q=80",
        "https://images.unsplash.com/photo-1666025959946-f53c44d972d4?auto=format&fit=crop&w=900&q=80"
    ];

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
            m_Cart.OnChange += OnCartChanged;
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

    private static string MenuImageFor(int productId) =>
        s_MenuImages[Math.Abs(productId) % s_MenuImages.Length];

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
        try
        {
            var sizeId = SelectedSizes.GetValueOrDefault(product.Id);
            var extra = sizeId > 0
                ? SizeOptions.GetValueOrDefault(product.Id)?.FirstOrDefault(s => s.Id == sizeId)?.AdditionalPrice ?? 0m
                : 0m;
            m_Cart.AddProduct(product, 1, sizeId > 0 ? sizeId : null, extra);
            ShowToast($"Added {product.Name} to cart");
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task AddSetMenu(MNU_SetMenuListDTO setMenu)
    {
        try
        {
            m_Cart.AddSetMenu(setMenu, 1);
            ShowToast($"Added {setMenu.Name} to cart");
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private void ShowToast(string message)
    {
        m_ToastMessage = message;
        _ = ClearToastLaterAsync();
    }

    private async void OnCartChanged() => await InvokeAsync(StateHasChanged);

    private async Task ClearToastLaterAsync()
    {
        await Task.Delay(3000);
        m_ToastMessage = null;
        await InvokeAsync(StateHasChanged);
    }

    public void Dispose()
    {
        m_Cart.OnChange -= OnCartChanged;
    }
}
