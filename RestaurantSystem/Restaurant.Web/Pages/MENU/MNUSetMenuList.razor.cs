using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUSetMenuList(
    IMNUCatalog catalog,
    IDbLogger logger) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;

    public IList<MNU_SetMenuListDTO> SetMenuList { get; set; } = new List<MNU_SetMenuListDTO>();
    public string ErrorMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try { await LoadAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load set menus. Please try again.";
        }
    }

    private async Task LoadAsync() =>
        SetMenuList = await Task.Run(() => m_Catalog.GetAllSetMenus());

    private async Task ToggleActiveAsync(MNU_SetMenuListDTO setMenu)
    {
        try
        {
            var entity = await Task.Run(() => m_Catalog.GetSetMenu(setMenu.Id));
            if (entity is null) return;

            entity.IsActive = !entity.IsActive;
            entity.RecordedBy = await CurrentUserNameAsync();
            await Task.Run(() => m_Catalog.UpdateSetMenu(entity));
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not update the set menu. Please try again.";
        }
    }
}
