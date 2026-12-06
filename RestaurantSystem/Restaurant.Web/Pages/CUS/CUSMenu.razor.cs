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
    private DotNetObjectReference<CUSMenu>? m_ScrollSpyRef;
    private bool m_CenterActiveChip;

    private static readonly string[] s_MenuImages =
    [
        "https://images.unsplash.com/photo-1546069901-ba9599a7e63c?auto=format&fit=crop&w=900&q=80",
        "https://images.unsplash.com/photo-1565299624946-b28f40a0ae38?auto=format&fit=crop&w=900&q=80",
        "https://images.unsplash.com/photo-1504674900247-0877df9cc836?auto=format&fit=crop&w=900&q=80",
        "https://images.unsplash.com/photo-1512621776951-a57141f2eefd?auto=format&fit=crop&w=900&q=80",
        "https://images.unsplash.com/photo-1565958011703-44f9829ba187?auto=format&fit=crop&w=900&q=80",
        "https://images.unsplash.com/photo-1476224203421-9ac39bcb3327?auto=format&fit=crop&w=900&q=80"
    ];

    private static readonly string[] s_CategoryAccents =
    [
        "#0b6b46", // emerald
        "#b45309", // amber
        "#9f1239", // wine
        "#0e7490", // teal
        "#7c3aed", // plum
        "#a16207"  // gold-brown
    ];

    public TimeSpan NowTimeOfDay => DateTime.Now.TimeOfDay;

    public IList<MNU_Category> Categories { get; set; } = new List<MNU_Category>();
    public IList<MNU_ProductListDTO> Products { get; set; } = new List<MNU_ProductListDTO>();
    public IList<MNU_SetMenuListDTO> SetMenus { get; set; } = new List<MNU_SetMenuListDTO>();
    public Dictionary<int, IList<MNU_SetMenuContentDTO>> SetMenuContents { get; set; } = new();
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

            // What each combo contains, so the card can list "Burger × 2, Fries × 1".
            var contents = await Task.Run(() => m_Catalog.GetAllSetMenuContents());
            foreach (var group in contents.GroupBy(c => c.SetMenuId))
                SetMenuContents[group.Key] = group.ToList();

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

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            try
            {
                m_ScrollSpyRef ??= DotNetObjectReference.Create(this);
                await JS.InvokeVoidAsync("rmsMenuScrollSpy.init", m_ScrollSpyRef);
            }
            catch (Exception ex)
            {
                // Highlighting is cosmetic — never break the menu page because of it.
                m_Log.CriticalEntry("menu", ex.ToString(), CurrentPath);
            }

            return;
        }

        if (!m_CenterActiveChip)
            return;

        m_CenterActiveChip = false;
        try
        {
            await JS.InvokeVoidAsync("rmsCenterCategoryChip");
        }
        catch
        {
            // Scrolling the chip rail is cosmetic only.
        }
    }

    /// <summary>Called from the scroll-spy script when the visible category changes.</summary>
    [JSInvokable]
    public Task SetActiveCategoryFromScroll(int categoryId)
    {
        if (m_ActiveCategoryId == categoryId)
            return Task.CompletedTask;

        m_ActiveCategoryId = categoryId;
        m_CenterActiveChip = true;
        return InvokeAsync(StateHasChanged);
    }

    private static string MenuImageFor(MNU_ProductListDTO product) =>
        product.HasImage
            ? $"/api/product-image/{product.Id}"
            : s_MenuImages[Math.Abs(product.Id) % s_MenuImages.Length];

    /// <summary>Combo cards use the set-menu image, offset so the fallback differs from products.</summary>
    private static string ComboImageFor(MNU_SetMenuListDTO setMenu) =>
        setMenu.HasImage
            ? $"/api/setmenu-image/{setMenu.Id}"
            : s_MenuImages[Math.Abs(setMenu.Id + 3) % s_MenuImages.Length];

    private static string CategoryAccent(int categoryId) =>
        s_CategoryAccents[Math.Abs(categoryId) % s_CategoryAccents.Length];

    private static string CategorySectionId(int categoryId) =>
        categoryId == -1 ? "cat-combo" : $"cat-{categoryId}";

    private async Task ScrollToCategoryAsync(int categoryId)
    {
        m_ActiveCategoryId = categoryId;
        m_CenterActiveChip = true;

        try
        {
            await JS.InvokeVoidAsync("rmsMenuScrollSpy.scrollTo", CategorySectionId(categoryId));
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry("menu", ex.ToString(), CurrentPath);
        }
    }

    private async Task ScrollCategoriesAsync(int delta)
    {
        try
        {
            await JS.InvokeVoidAsync("ttScrollContainer", "rms-cat-track", delta);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry("menu", ex.ToString(), CurrentPath);
        }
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
            if (!MNU_Availability.IsAvailableAt(product.AvailableFrom, product.AvailableTo, DateTime.Now.TimeOfDay))
            {
                ShowToast($"{product.Name} is not available right now.");
                return;
            }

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
        m_ScrollSpyRef?.Dispose();
        m_ScrollSpyRef = null;

        try
        {
            _ = JS.InvokeVoidAsync("rmsMenuScrollSpy.dispose");
        }
        catch
        {
            // The circuit may already be gone during navigation.
        }
    }
}
