using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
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

    // Image upload (mirrors MNUProductEdit)
    private IBrowserFile? m_ImageFile;
    public string? PreviewUrl { get; set; }
    public bool HasExistingImage { get; set; }
    private const long MaxImageBytes = 5 * 1024 * 1024;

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
                    HasExistingImage = existing.ImageData is { Length: > 0 };
                    if (HasExistingImage)
                        PreviewUrl = $"/api/setmenu-image/{Id}";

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

    private async Task OnImageSelectedAsync(InputFileChangeEventArgs e)
    {
        m_ImageFile = e.File;

        if (m_ImageFile.Size > MaxImageBytes)
        {
            ErrorMessage = "Image exceeds the 5 MB limit.";
            m_ImageFile = null;
            PreviewUrl = HasExistingImage ? $"/api/setmenu-image/{Id}" : null;
            return;
        }

        // Show inline preview via data URI
        await using var stream = m_ImageFile.OpenReadStream(MaxImageBytes);
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        var bytes = ms.ToArray();
        PreviewUrl = $"data:{m_ImageFile.ContentType};base64,{Convert.ToBase64String(bytes)}";
        ErrorMessage = string.Empty;
    }

    private void RemoveImage()
    {
        m_ImageFile = null;
        Model.ImageData = null;
        Model.ImageContentType = null;
        HasExistingImage = false;
        PreviewUrl = null;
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

            // Read image bytes if a new file was selected
            if (m_ImageFile is not null)
            {
                await using var stream = m_ImageFile.OpenReadStream(MaxImageBytes);
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms);
                Model.ImageData = ms.ToArray();
                Model.ImageContentType = m_ImageFile.ContentType;
            }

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
