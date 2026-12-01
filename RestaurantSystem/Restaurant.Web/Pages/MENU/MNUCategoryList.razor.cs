using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUCategoryList(
    IMNUCatalog catalog,
    IDbLogger logger) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;

    public IList<MNU_Category> CategoryList { get; set; } = new List<MNU_Category>();

    protected override async Task OnInitializedAsync()
    {
        try { await LoadAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task LoadAsync() =>
        CategoryList = await Task.Run(() => m_Catalog.GetAllCategories());

    private async Task ToggleActiveAsync(MNU_Category category)
    {
        try
        {
            category.IsActive = !category.IsActive;
            category.RecordedBy = await CurrentUserNameAsync();
            await Task.Run(() => m_Catalog.UpdateCategory(category));
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not update the category. Please try again.";
        }
    }

    public string ErrorMessage { get; set; } = string.Empty;
}
