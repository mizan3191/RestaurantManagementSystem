using Microsoft.AspNetCore.Components.Forms;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.ADM;
using Restaurant.Domain.ADM;

namespace Restaurant.Web.Pages.ADM;

public partial class ADMDocumentList(
    IADMProjectDocument docs,
    IDbLogger logger) : SecurityPage
{
    private readonly IADMProjectDocument m_Docs = docs;
    private readonly IDbLogger m_Log = logger;

    // List
    public IList<ADM_ProjectDocumentListDTO> Documents { get; set; } = new List<ADM_ProjectDocumentListDTO>();
    public string? FilterType { get; set; }

    // Upload form
    public string UploadType { get; set; } = DocumentType.FoodGallery;
    public string UploadTitle { get; set; } = string.Empty;
    public int UploadOrder { get; set; }
    private IBrowserFile? m_UploadFile;

    // State
    public bool IsBusy { get; set; }
    public string? ErrorMessage { get; set; }
    public string? SuccessMessage { get; set; }

    // Max upload size: 5 MB
    private const long MaxFileSizeBytes = 5 * 1024 * 1024;

    protected override async Task OnInitializedAsync()
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        ErrorMessage = null;
        SuccessMessage = null;
        try
        {
            var all = await Task.Run(() => m_Docs.GetAllDocuments());
            Documents = string.IsNullOrWhiteSpace(FilterType)
                ? all
                : all.Where(d => d.DocumentType == FilterType).ToList();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load documents.";
        }
    }

    private void OnFileSelected(InputFileChangeEventArgs e)
    {
        m_UploadFile = e.File;
    }

    private async Task UploadAsync()
    {
        ErrorMessage = null;
        SuccessMessage = null;

        if (m_UploadFile is null)
        {
            ErrorMessage = "Please choose an image file.";
            return;
        }

        if (m_UploadFile.Size > MaxFileSizeBytes)
        {
            ErrorMessage = $"File exceeds the 5 MB limit ({m_UploadFile.Size / 1024 / 1024} MB).";
            return;
        }

        if (string.IsNullOrWhiteSpace(UploadTitle))
        {
            ErrorMessage = "Title is required.";
            return;
        }

        try
        {
            IsBusy = true;

            await using var stream = m_UploadFile.OpenReadStream(MaxFileSizeBytes);
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            var bytes = ms.ToArray();

            var entity = new ADM_ProjectDocument
            {
                DocumentType = UploadType,
                Title        = UploadTitle.Trim(),
                FileName     = m_UploadFile.Name,
                ContentType  = m_UploadFile.ContentType,
                ImageData    = bytes,
                DisplayOrder = UploadOrder,
                IsActive     = true,
                RecordedBy   = await CurrentUserNameAsync(),
                RecordedOn   = DateTime.Now
            };

            var id = await Task.Run(() => m_Docs.CreateDocument(entity));

            SuccessMessage = $"Uploaded \"{entity.Title}\" (ID {id}) successfully.";
            UploadTitle = string.Empty;
            UploadOrder = 0;
            m_UploadFile = null;

            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Upload failed. " + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ToggleActiveAsync(ADM_ProjectDocumentListDTO row)
    {
        try
        {
            var entity = await Task.Run(() => m_Docs.GetDocument(row.Id));
            if (entity is null) return;

            entity.IsActive = !entity.IsActive;
            await Task.Run(() => m_Docs.UpdateDocument(entity));
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not update the record.";
        }
    }

    private async Task DeleteAsync(int id)
    {
        try
        {
            await Task.Run(() => m_Docs.DeleteDocument(id));
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not delete the record.";
        }
    }

    private async Task MoveOrderAsync(ADM_ProjectDocumentListDTO row, int delta)
    {
        try
        {
            var newOrder = row.DisplayOrder + delta;
            if (newOrder < 0) newOrder = 0;
            await Task.Run(() => m_Docs.UpdateDisplayOrder(row.Id, newOrder));
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not update display order.";
        }
    }

    private static string ImageSrc(int id) => $"/api/document-image/{id}";

    public string DocumentTypeLabel(string type) =>
        DocumentType.Labels.TryGetValue(type, out var label) ? label : type;
}
