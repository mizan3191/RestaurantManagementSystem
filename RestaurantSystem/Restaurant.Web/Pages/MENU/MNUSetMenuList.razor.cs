using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUSetMenuList(IMNUCatalog catalog, IDbLogger logger) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;

    public IList<MNU_SetMenuListDTO> SetMenuList { get; set; } = new List<MNU_SetMenuListDTO>();

    protected override async Task OnInitializedAsync()
    {
        try { SetMenuList = await Task.Run(() => m_Catalog.GetAllSetMenus()); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }
}
