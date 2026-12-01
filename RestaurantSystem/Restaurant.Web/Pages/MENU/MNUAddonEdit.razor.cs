using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUAddonEdit(
    IMNUCatalog catalog,
    IDbLogger logger,
    NavigationManager navigation) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;

    [SupplyParameterFromQuery(Name = "id")]
    public int Id { get; set; }

    public MNU_Addon Model { get; set; } = new();
    public bool IsEdit => Id > 0;
    public bool IsSaving { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            if (IsEdit)
            {
                var existing = await Task.Run(() => m_Catalog.GetAddon(Id));
                if (existing is not null) Model = existing;
                else ErrorMessage = "Addon not found.";
            }
            else
            {
                Model = new MNU_Addon
                {
                    IsActive = true,
                    RecordedBy = await CurrentUserNameAsync(),
                    RecordedOn = DateTime.Now
                };
            }
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load the addon. Please try again.";
        }
    }

    private async Task SaveAsync()
    {
        try
        {
            IsSaving = true;
            ErrorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(Model.Name))
            {
                ErrorMessage = "Name is required.";
                return;
            }

            Model.RecordedBy = await CurrentUserNameAsync();

            if (IsEdit) await Task.Run(() => m_Catalog.UpdateAddon(Model));
            else await Task.Run(() => m_Catalog.CreateAddon(Model));

            m_Navigation.NavigateTo(Navigator.AddonList);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not save the addon. Please try again.";
        }
        finally { IsSaving = false; }
    }
}
