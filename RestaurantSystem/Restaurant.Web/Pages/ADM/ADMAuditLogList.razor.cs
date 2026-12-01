using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.ADM;
using Restaurant.Domain.ADM;

namespace Restaurant.Web.Pages.ADM;

public partial class ADMAuditLogList(IADMAudit audit, IDbLogger logger) : SecurityPage
{
    private readonly IADMAudit m_Audit = audit;
    private readonly IDbLogger m_Log = logger;

    public IList<ADM_AuditLogListDTO> AuditLogs { get; set; } = new List<ADM_AuditLogListDTO>();

    protected override async Task OnInitializedAsync()
    {
        try { AuditLogs = await Task.Run(() => m_Audit.GetRecentAuditLogs()); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }
}
