using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUAddonList(
    IMNUCatalog catalog,
    IDbLogger logger) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;

    public IList<MNU_Addon> AddonList { get; set; } = new List<MNU_Addon>();
    public string ErrorMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try { await LoadAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load addons. Please try again.";
        }
    }

    private async Task LoadAsync() => AddonList = await Task.Run(() => m_Catalog.GetAllAddons());

    private async Task ToggleActiveAsync(MNU_Addon addon)
    {
        try
        {
            addon.IsActive = !addon.IsActive;
            addon.RecordedBy = await CurrentUserNameAsync();
            await Task.Run(() => m_Catalog.UpdateAddon(addon));
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not update the addon. Please try again.";
        }
    }
}
