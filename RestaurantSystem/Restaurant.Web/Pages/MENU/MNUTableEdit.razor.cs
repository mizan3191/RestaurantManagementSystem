using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUTableEdit(
    IMNUCatalog catalog,
    IDbLogger logger,
    NavigationManager navigation) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;

    [SupplyParameterFromQuery(Name = "id")]
    public int Id { get; set; }

    public ORD_Table Model { get; set; } = new();
    public bool IsEdit => Id > 0;
    public bool IsSaving { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            if (IsEdit)
            {
                var existing = await Task.Run(() => m_Catalog.GetTable(Id));
                if (existing is not null) Model = existing;
                else ErrorMessage = "Table not found.";
            }
            else
            {
                Model = new ORD_Table
                {
                    Capacity = 2,
                    IsActive = true,
                    RecordedBy = await CurrentUserNameAsync(),
                    RecordedOn = DateTime.Now
                };
            }
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load the table. Please try again.";
        }
    }

    private async Task SaveAsync()
    {
        try
        {
            IsSaving = true;
            ErrorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(Model.TableNo) || Model.Capacity < 1)
            {
                ErrorMessage = "Table no and capacity (at least 1) are required.";
                return;
            }

            Model.RecordedBy = await CurrentUserNameAsync();

            if (IsEdit) await Task.Run(() => m_Catalog.UpdateTable(Model));
            else await Task.Run(() => m_Catalog.CreateTable(Model));

            m_Navigation.NavigateTo(Navigator.TableList);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not save the table. Please try again.";
        }
        finally { IsSaving = false; }
    }
}
