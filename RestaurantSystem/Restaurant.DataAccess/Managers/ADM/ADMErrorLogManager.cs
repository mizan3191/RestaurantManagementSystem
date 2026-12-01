using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.ADM;
using Restaurant.DataAccess.Managers.Common;
using Restaurant.Domain.ADM;

namespace Restaurant.DataAccess.Managers.ADM;

public class ADMErrorLogManager : BaseDataManager, IADMErrorLog
{
    public ADMErrorLogManager(IDbContextFactory<RestaurantDbConModel> contextFactory) : base(contextFactory)
    {
    }

    public IList<ADM_ErrorLogListDTO> GetRecentErrorLogs(int take = 200)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.ADM_ErrorLogs
                .AsNoTracking()
                .OrderByDescending(x => x.CreatedAt)
                .Take(take)
                .Select(x => new ADM_ErrorLogListDTO
                {
                    Id = x.Id,
                    Message = x.Message,
                    InnerException = x.InnerException,
                    StackTrace = x.StackTrace,
                    RequestPath = x.RequestPath,
                    UserName = x.UserName,
                    CreatedAt = x.CreatedAt
                }).ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public void LogError(ADM_ErrorLog errorLog)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.ADM_ErrorLogs.Add(errorLog);
            _dbContext.SaveChanges();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public void DeleteErrorLog(int id)
    {
        try
        {
            using var _dbContext = NewContext();
            var entity = _dbContext.ADM_ErrorLogs.Find(id);
            if (entity is null) return;
            _dbContext.ADM_ErrorLogs.Remove(entity);
            _dbContext.SaveChanges();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public void ClearErrorLogs()
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.ADM_ErrorLogs.ExecuteDelete();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }
}
