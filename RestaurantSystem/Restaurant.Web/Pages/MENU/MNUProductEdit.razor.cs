using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUProductEdit(
    IMNUCatalog catalog,
    IDbLogger logger,
    NavigationManager navigation) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;

    [SupplyParameterFromQuery(Name = "id")]
    public int Id { get; set; }

    public MNU_Product Model { get; set; } = new();
    public IList<MNU_Category> Categories { get; set; } = new List<MNU_Category>();
    public bool IsEdit => Id > 0;
    public bool IsSaving { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var userName = await CurrentUserNameAsync();
            Categories = await Task.Run(() => m_Catalog.GetAllCategories());

            if (IsEdit)
            {
                var existing = await Task.Run(() => m_Catalog.GetProduct(Id));
                if (existing is not null) Model = existing;
            }
            else
            {
                Model = new MNU_Product { IsActive = true, RecordedBy = userName, RecordedOn = DateTime.Now };
            }
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task SaveAsync()
    {
        try
        {
            IsSaving = true;
            ErrorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(Model.Name) || Model.CategoryId <= 0)
            {
                ErrorMessage = "Name and category are required.";
                return;
            }

            var userName = await CurrentUserNameAsync();
            Model.RecordedBy = userName;

            if (IsEdit) await Task.Run(() => m_Catalog.UpdateProduct(Model));
            else await Task.Run(() => m_Catalog.CreateProduct(Model));

            m_Navigation.NavigateTo(Navigator.ProductList);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not save the product. Please try again.";
        }
        finally
        {
            IsSaving = false;
        }
    }
}
