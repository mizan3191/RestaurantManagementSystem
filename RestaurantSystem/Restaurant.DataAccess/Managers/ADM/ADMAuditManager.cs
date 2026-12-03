using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.ADM;
using Restaurant.DataAccess.Managers.Common;
using Restaurant.Domain.ADM;

namespace Restaurant.DataAccess.Managers.ADM;

public class ADMAuditManager : BaseDataManager, IADMAudit
{
    public ADMAuditManager(IDbContextFactory<RestaurantDbConModel> contextFactory) : base(contextFactory)
    {
    }

    public IList<ADM_AuditLogListDTO> GetRecentAuditLogs(int take = 100)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.ADM_AuditLogs
                .AsNoTracking()
                .OrderByDescending(a => a.Timestamp)
                .Take(take)
                .Select(a => new ADM_AuditLogListDTO
                {
                    Id = a.Id,
                    EntityName = a.EntityName,
                    EntityId = a.EntityId,
                    Action = a.Action,
                    OldValues = a.OldValues,
                    NewValues = a.NewValues,
                    UserId = a.UserId,
                    Timestamp = a.Timestamp
                }).ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public void DeleteAuditLog(int id)
    {
        try
        {
            using var _dbContext = NewContext();
            var entity = _dbContext.ADM_AuditLogs.Find(id);
            if (entity is null) return;
            _dbContext.ADM_AuditLogs.Remove(entity);
            _dbContext.SaveChanges();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public void ClearAuditLogs()
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.ADM_AuditLogs.ExecuteDelete();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }
}
