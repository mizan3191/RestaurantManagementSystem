using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.ADM;
using Restaurant.DataAccess.Managers.Common;
using Restaurant.Domain.ADM;

namespace Restaurant.DataAccess.Managers.ADM;

public class ADMProjectDocumentManager : BaseDataManager, IADMProjectDocument
{
    public ADMProjectDocumentManager(IDbContextFactory<RestaurantDbConModel> contextFactory)
        : base(contextFactory) { }

    #region Queries

    public IList<ADM_ProjectDocumentListDTO> GetAllDocuments()
    {
        try
        {
            using var db = NewContext();
            return db.ADM_ProjectDocuments
                .AsNoTracking()
                .OrderBy(d => d.DocumentType)
                .ThenBy(d => d.DisplayOrder)
                .Select(d => new ADM_ProjectDocumentListDTO
                {
                    Id           = d.Id,
                    DocumentType = d.DocumentType,
                    Title        = d.Title,
                    FileName     = d.FileName,
                    ContentType  = d.ContentType,
                    DisplayOrder = d.DisplayOrder,
                    IsActive     = d.IsActive,
                    RecordedOn   = d.RecordedOn
                }).ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public IList<ADM_ProjectDocumentListDTO> GetDocumentsByType(string documentType)
    {
        try
        {
            using var db = NewContext();
            return db.ADM_ProjectDocuments
                .AsNoTracking()
                .Where(d => d.DocumentType == documentType && d.IsActive)
                .OrderBy(d => d.DisplayOrder)
                .Select(d => new ADM_ProjectDocumentListDTO
                {
                    Id           = d.Id,
                    DocumentType = d.DocumentType,
                    Title        = d.Title,
                    FileName     = d.FileName,
                    ContentType  = d.ContentType,
                    DisplayOrder = d.DisplayOrder,
                    IsActive     = d.IsActive,
                    RecordedOn   = d.RecordedOn
                }).ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public ADM_ProjectDocument? GetDocument(int id)
    {
        try
        {
            return FindEntity<ADM_ProjectDocument>(id);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public (byte[] Data, string ContentType)? GetImageData(int id)
    {
        try
        {
            using var db = NewContext();
            var row = db.ADM_ProjectDocuments
                .AsNoTracking()
                .Where(d => d.Id == id && d.IsActive)
                .Select(d => new { d.ImageData, d.ContentType })
                .FirstOrDefault();

            if (row is null || row.ImageData.Length == 0) return null;
            return (row.ImageData, row.ContentType);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion

    #region Commands

    public int CreateDocument(ADM_ProjectDocument entity)
    {
        try
        {
            return AddEntity(entity);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateDocument(ADM_ProjectDocument entity)
    {
        try
        {
            return UpdateEntity(entity);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool DeleteDocument(int id)
    {
        try
        {
            return RemoveEntity<ADM_ProjectDocument>(id);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateDisplayOrder(int id, int newOrder)
    {
        try
        {
            using var db = NewContext();
            var entity = db.ADM_ProjectDocuments.Find(id);
            if (entity is null) return false;
            entity.DisplayOrder = newOrder;
            db.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion
}
