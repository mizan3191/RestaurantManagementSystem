using Restaurant.Domain.ADM;

namespace Restaurant.DataAccess.Ifaces.ADM;

public interface IADMProjectDocument
{
    IList<ADM_ProjectDocumentListDTO> GetAllDocuments();
    IList<ADM_ProjectDocumentListDTO> GetDocumentsByType(string documentType);
    ADM_ProjectDocument? GetDocument(int id);

    /// <summary>Returns the image bytes and content-type for the img src data URI.</summary>
    (byte[] Data, string ContentType)? GetImageData(int id);

    int CreateDocument(ADM_ProjectDocument entity);
    bool UpdateDocument(ADM_ProjectDocument entity);
    bool DeleteDocument(int id);

    /// <summary>Reorder documents of the same type after drag/drop or up-down click.</summary>
    bool UpdateDisplayOrder(int id, int newOrder);
}
