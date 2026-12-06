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
    public string SearchText { get; set; } = string.Empty;

    // Upload form
    public string UploadType { get; set; } = DocumentType.FoodGallery;
    public string UploadTitle { get; set; } = string.Empty;
    public int UploadOrder { get; set; }
    public string? UploadFileName { get; private set; }
    private IBrowserFile? m_UploadFile;

    // State
    public bool IsBusy { get; set; }
    public string? ErrorMessage { get; set; }
    public string? SuccessMessage { get; set; }

    // Max upload size: 5 MB
    private const long MaxFileSizeBytes = 5 * 1024 * 1024;

    public int AllCount => Documents.Count;
    public int ActiveCount => Documents.Count(d => d.IsActive);
    public int HiddenCount => Documents.Count(d => !d.IsActive);
    public int SectionCount => Documents.Select(d => d.DocumentType).Distinct().Count();

    public IReadOnlyList<ADM_ProjectDocumentListDTO> FilteredDocuments
    {
        get
        {
            IEnumerable<ADM_ProjectDocumentListDTO> query = Documents;

            if (!string.IsNullOrWhiteSpace(FilterType))
                query = query.Where(d => d.DocumentType == FilterType);

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var term = SearchText.Trim();
                query = query.Where(d =>
                    d.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    d.FileName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    DocumentTypeLabel(d.DocumentType).Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            return query
                .OrderBy(d => d.DocumentType)
                .ThenBy(d => d.DisplayOrder)
                .ThenBy(d => d.Id)
                .ToList();
        }
    }

    public int CountFor(string type) => Documents.Count(d => d.DocumentType == type);

    public void ShowAll() => FilterType = null;
    public void ShowType(string type) => FilterType = type;

    protected override async Task OnInitializedAsync()
    {
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            Documents = await Task.Run(() => m_Docs.GetAllDocuments());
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
        UploadFileName = e.File?.Name;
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

            UploadTitle = string.Empty;
            UploadOrder = 0;
            m_UploadFile = null;
            UploadFileName = null;

            await LoadAsync();
            SuccessMessage = $"Uploaded \"{entity.Title}\" (ID {id}) successfully.";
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
        ErrorMessage = null;
        SuccessMessage = null;
        try
        {
            var entity = await Task.Run(() => m_Docs.GetDocument(row.Id));
            if (entity is null) return;

            entity.IsActive = !entity.IsActive;
            await Task.Run(() => m_Docs.UpdateDocument(entity));

            await LoadAsync();
            SuccessMessage = $"\"{row.Title}\" is now {(entity.IsActive ? "visible" : "hidden")} on the landing page.";
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not update the record.";
        }
    }

    private async Task DeleteAsync(ADM_ProjectDocumentListDTO row)
    {
        ErrorMessage = null;
        SuccessMessage = null;
        try
        {
            await Task.Run(() => m_Docs.DeleteDocument(row.Id));
            await LoadAsync();
            SuccessMessage = $"Deleted \"{row.Title}\".";
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not delete the record.";
        }
    }

    private async Task MoveOrderAsync(ADM_ProjectDocumentListDTO row, int delta)
    {
        ErrorMessage = null;
        SuccessMessage = null;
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
