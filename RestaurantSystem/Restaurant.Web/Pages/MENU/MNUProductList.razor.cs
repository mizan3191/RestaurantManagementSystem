using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUProductList(IMNUCatalog catalog, IDbLogger logger) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;

    // All products loaded from DB
    private IList<MNU_ProductListDTO> m_AllProducts = new List<MNU_ProductListDTO>();

    // Groups shown in the grid: Category → products
    public IList<CategoryGroup> Groups { get; set; } = new List<CategoryGroup>();

    // Active category filter — null means "all"
    public int? FilterCategoryId { get; set; }
    public IList<MNU_Category> Categories { get; set; } = new List<MNU_Category>();

    protected override async Task OnInitializedAsync()
    {
        try
        {
            Categories = await Task.Run(() => m_Catalog.GetAllCategories());
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task LoadAsync()
    {
        m_AllProducts = await Task.Run(() => m_Catalog.GetAllProducts());
        BuildGroups();
    }

    private void BuildGroups()
    {
        var source = FilterCategoryId.HasValue
            ? m_AllProducts.Where(p => p.CategoryId == FilterCategoryId.Value)
            : m_AllProducts;

        Groups = source
            .GroupBy(p => new { p.CategoryId, p.CategoryName })
            .OrderBy(g => g.Key.CategoryName)
            .Select(g => new CategoryGroup(
                g.Key.CategoryId,
                g.Key.CategoryName,
                g.OrderBy(p => p.Name).ToList()))
            .ToList();
    }

    private async Task OnCategoryFilterChangedAsync(ChangeEventArgs e)
    {
        try
        {
            FilterCategoryId = int.TryParse(e.Value?.ToString(), out var id) && id > 0 ? id : null;
            BuildGroups();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    public sealed record CategoryGroup(int CategoryId, string CategoryName, IList<MNU_ProductListDTO> Products);
}
