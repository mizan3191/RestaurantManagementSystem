using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUSetMenuEdit(
    IMNUCatalog catalog,
    IDbLogger logger,
    NavigationManager navigation) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;
    private readonly List<int> m_RemovedItemIds = new();

    [SupplyParameterFromQuery(Name = "id")]
    public int Id { get; set; }

    public MNU_SetMenu Model { get; set; } = new();
    public IList<MNU_ProductListDTO> Products { get; set; } = new List<MNU_ProductListDTO>();
    public List<SetMenuItemRow> Items { get; set; } = new();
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
                var existing = await Task.Run(() => m_Catalog.GetSetMenu(Id));
                if (existing is not null)
                {
                    Model = existing;
                    var savedItems = await Task.Run(() => m_Catalog.GetSetMenuItems(Id));
                    Items = savedItems.Select(i => new SetMenuItemRow
                    {
                        Id = i.Id,
                        ProductId = i.ProductId,
                        Quantity = i.Quantity
                    }).ToList();
                }
                else ErrorMessage = "Set menu not found.";
            }
            else
            {
                Model = new MNU_SetMenu
                {
                    IsActive = true,
                    RecordedBy = await CurrentUserNameAsync(),
                    RecordedOn = DateTime.Now
                };
                Items.Add(new SetMenuItemRow());
            }
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load the set menu. Please try again.";
        }
    }

    private void AddItem() => Items.Add(new SetMenuItemRow());

    private void RemoveItem(SetMenuItemRow row)
    {
        if (row.Id > 0) m_RemovedItemIds.Add(row.Id);
        Items.Remove(row);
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

            if (Items.Any(i => i.ProductId <= 0 || i.Quantity < 1))
            {
                ErrorMessage = "Every combo item needs a product and a quantity of at least 1.";
                return;
            }

            var user = await CurrentUserNameAsync();
            Model.RecordedBy = user;

            int setMenuId;
            if (IsEdit)
            {
                await Task.Run(() => m_Catalog.UpdateSetMenu(Model));
                setMenuId = Id;
            }
            else
            {
                setMenuId = await Task.Run(() => m_Catalog.CreateSetMenu(Model));
            }

            foreach (var removedId in m_RemovedItemIds.Distinct())
                await Task.Run(() => m_Catalog.DeleteSetMenuItem(removedId));

            foreach (var row in Items)
            {
                var entity = new MNU_SetMenuItem
                {
                    Id = row.Id,
                    SetMenuId = setMenuId,
                    ProductId = row.ProductId,
                    Quantity = row.Quantity,
                    IsActive = true,
                    RecordedBy = user,
                    RecordedOn = DateTime.Now
                };

                if (row.Id > 0)
                    await Task.Run(() => m_Catalog.UpdateSetMenuItem(entity));
                else
                    await Task.Run(() => m_Catalog.CreateSetMenuItem(entity));
            }

            m_Navigation.NavigateTo(Navigator.SetMenuList);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not save the set menu. Please try again.";
        }
        finally { IsSaving = false; }
    }

    public sealed class SetMenuItemRow
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public int Quantity { get; set; } = 1;
    }
}
