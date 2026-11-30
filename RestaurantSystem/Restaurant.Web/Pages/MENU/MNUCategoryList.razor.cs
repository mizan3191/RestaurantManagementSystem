using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Pages.MENU;

/// <summary>Page model — SecurityPage + m_ fields + try/catch + log + throw.</summary>
public partial class MNUCategoryList(IMNUCatalog catalog, IDbLogger logger) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;

    public IList<MNU_Category> CategoryList { get; set; } = new List<MNU_Category>();

    protected override async Task OnInitializedAsync()
    {
        try
        {
            CategoryList = await Task.Run(() => m_Catalog.GetAllCategories());
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }
}
