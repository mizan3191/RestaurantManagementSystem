using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUProductSizeEdit(
    IMNUCatalog catalog,
    IDbLogger logger,
    NavigationManager navigation) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;

    [SupplyParameterFromQuery(Name = "id")]
    public int Id { get; set; }

    public MNU_ProductSize Model { get; set; } = new();
    public IList<MNU_ProductListDTO> Products { get; set; } = new List<MNU_ProductListDTO>();
    public bool IsEdit => Id > 0;
    public bool IsSaving { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            Products = await Task.Run(() => m_Catalog.GetAllProducts());

            if (IsEdit)
            {
                var existing = await Task.Run(() => m_Catalog.GetProductSize(Id));
                if (existing is not null) Model = existing;
                else ErrorMessage = "Size not found.";
            }
            else
            {
                Model = new MNU_ProductSize
                {
                    SizeName = "Regular",
                    AdditionalPrice = 0m,
                    IsActive = true,
                    RecordedBy = await CurrentUserNameAsync(),
                    RecordedOn = DateTime.Now
                };
            }
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load the size. Please try again.";
        }
    }

    private async Task SaveAsync()
    {
        try
        {
            IsSaving = true;
            ErrorMessage = string.Empty;

            if (Model.ProductId <= 0 || string.IsNullOrWhiteSpace(Model.SizeName))
            {
                ErrorMessage = "Product and size name are required.";
                return;
            }

            Model.RecordedBy = await CurrentUserNameAsync();

            if (IsEdit) await Task.Run(() => m_Catalog.UpdateProductSize(Model));
            else await Task.Run(() => m_Catalog.CreateProductSize(Model));

            m_Navigation.NavigateTo(Navigator.ProductSizeList);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not save the size. Please try again.";
        }
        finally { IsSaving = false; }
    }
}
