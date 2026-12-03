using Restaurant.Domain.ADM;

namespace Restaurant.DataAccess.Ifaces.ADM;

public interface IADMAudit
{
    IList<ADM_AuditLogListDTO> GetRecentAuditLogs(int take = 100);
    void DeleteAuditLog(int id);
    void ClearAuditLogs();
}
