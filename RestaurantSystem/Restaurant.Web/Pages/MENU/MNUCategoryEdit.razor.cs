using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUCategoryEdit(
    IMNUCatalog catalog,
    IDbLogger logger,
    NavigationManager navigation) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;

    [SupplyParameterFromQuery(Name = "id")]
    public int Id { get; set; }

    public MNU_Category Model { get; set; } = new();
    public bool IsEdit => Id > 0;
    public bool IsSaving { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            if (IsEdit)
            {
                var existing = await Task.Run(() => m_Catalog.GetCategory(Id));
                if (existing is not null) Model = existing;
                else ErrorMessage = "Category not found.";
            }
            else
            {
                Model = new MNU_Category
                {
                    DisplayOrder = 1,
                    IsActive = true,
                    RecordedBy = await CurrentUserNameAsync(),
                    RecordedOn = DateTime.Now
                };
            }
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load the category. Please try again.";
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

            if (IsEdit) await Task.Run(() => m_Catalog.UpdateCategory(Model));
            else await Task.Run(() => m_Catalog.CreateCategory(Model));

            m_Navigation.NavigateTo(Navigator.CategoryList);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not save the category. Please try again.";
        }
        finally { IsSaving = false; }
    }
}
