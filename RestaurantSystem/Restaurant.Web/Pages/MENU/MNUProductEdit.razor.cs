using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.MENU;
using System.Globalization;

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

    // Image upload
    private IBrowserFile? m_ImageFile;
    public string? PreviewUrl { get; set; }
    public bool HasExistingImage { get; set; }
    private const long MaxImageBytes = 5 * 1024 * 1024;

    // Serving window (HTML time inputs bind to these strings)
    public string? AvailableFromText { get; set; }
    public string? AvailableToText { get; set; }

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var userName = await CurrentUserNameAsync();
            Categories = await Task.Run(() => m_Catalog.GetAllCategories());

            if (IsEdit)
            {
                var existing = await Task.Run(() => m_Catalog.GetProduct(Id));
                if (existing is not null)
                {
                    Model = existing;
                    HasExistingImage = existing.ImageData is { Length: > 0 };
                    if (HasExistingImage)
                        PreviewUrl = $"/api/product-image/{Id}";
                }
            }
            else
            {
                Model = new MNU_Product { IsActive = true, RecordedBy = userName, RecordedOn = DateTime.Now };
            }

            AvailableFromText = FormatTime(Model.AvailableFrom);
            AvailableToText = FormatTime(Model.AvailableTo);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task OnImageSelectedAsync(InputFileChangeEventArgs e)
    {
        m_ImageFile = e.File;

        if (m_ImageFile.Size > MaxImageBytes)
        {
            ErrorMessage = $"Image exceeds the 5 MB limit.";
            m_ImageFile = null;
            PreviewUrl = HasExistingImage ? $"/api/product-image/{Id}" : null;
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

            if (!TryParseServingTime(AvailableFromText, out var availableFrom) ||
                !TryParseServingTime(AvailableToText, out var availableTo))
            {
                ErrorMessage = "Serving hours must be valid times (for example 06:00).";
                return;
            }

            if (availableFrom.HasValue && availableTo.HasValue && availableFrom == availableTo)
            {
                ErrorMessage = "Serving start and end time cannot be the same.";
                return;
            }

            Model.AvailableFrom = availableFrom;
            Model.AvailableTo = availableTo;

            // Read image bytes if a new file was selected
            if (m_ImageFile is not null)
            {
                await using var stream = m_ImageFile.OpenReadStream(MaxImageBytes);
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms);
                Model.ImageData = ms.ToArray();
                Model.ImageContentType = m_ImageFile.ContentType;
            }

            var userName = await CurrentUserNameAsync();
            Model.RecordedBy = userName;
            if (!IsEdit) Model.RecordedOn = DateTime.Now;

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

    private static string FormatTime(TimeSpan? value) =>
        value.HasValue ? value.Value.ToString(@"hh\:mm", CultureInfo.InvariantCulture) : string.Empty;

    private void OnAvailableFromChanged(ChangeEventArgs e) =>
        AvailableFromText = e.Value?.ToString();

    private void OnAvailableToChanged(ChangeEventArgs e) =>
        AvailableToText = e.Value?.ToString();

    private static bool TryParseServingTime(string? text, out TimeSpan? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;

        var trimmed = text.Trim();
        if (!TimeSpan.TryParseExact(trimmed, new[] { @"hh\:mm", @"h\:mm", @"hh\:mm\:ss", @"h\:mm\:ss" },
                CultureInfo.InvariantCulture, out var parsed) &&
            !TimeSpan.TryParse(trimmed, CultureInfo.InvariantCulture, out parsed))
        {
            return false;
        }

        if (parsed < TimeSpan.Zero || parsed >= TimeSpan.FromHours(24))
            return false;

        value = parsed;
        return true;
    }
}
