using Restaurant.Domain.ADM;

namespace Restaurant.DataAccess.Ifaces.ADM;

public interface IADMErrorLog
{
    IList<ADM_ErrorLogListDTO> GetRecentErrorLogs(int take = 200);
    void LogError(ADM_ErrorLog errorLog);
    void DeleteErrorLog(int id);
    void ClearErrorLogs();
}
