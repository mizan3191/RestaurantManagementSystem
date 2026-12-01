using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUProductList(IMNUCatalog catalog, IDbLogger logger) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;

    public IList<MNU_ProductListDTO> ProductList { get; set; } = new List<MNU_ProductListDTO>();

    public string SearchText { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try { await LoadAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task LoadAsync()
    {
        var all = await Task.Run(() => m_Catalog.GetAllProducts());
        ProductList = string.IsNullOrWhiteSpace(SearchText)
            ? all
            : all.Where(p => p.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private async Task OnSearchAsync(ChangeEventArgs args)
    {
        try
        {
            SearchText = args.Value?.ToString() ?? string.Empty;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }
}
