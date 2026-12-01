using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUProductSizeList(
    IMNUCatalog catalog,
    IDbLogger logger) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;

    public IList<MNU_ProductSize> SizeList { get; set; } = new List<MNU_ProductSize>();
    private readonly Dictionary<int, string> m_ProductNames = new();
    public string ErrorMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var products = await Task.Run(() => m_Catalog.GetAllProducts());
            foreach (var product in products)
                m_ProductNames[product.Id] = product.Name;

            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load product sizes. Please try again.";
        }
    }

    private async Task LoadAsync() =>
        SizeList = await Task.Run(() => m_Catalog.GetAllProductSizes());

    public string ProductName(int productId) =>
        m_ProductNames.TryGetValue(productId, out var name) ? name : $"#{productId}";

    private async Task ToggleActiveAsync(MNU_ProductSize size)
    {
        try
        {
            size.IsActive = !size.IsActive;
            size.RecordedBy = await CurrentUserNameAsync();
            await Task.Run(() => m_Catalog.UpdateProductSize(size));
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not update the size. Please try again.";
        }
    }
}
