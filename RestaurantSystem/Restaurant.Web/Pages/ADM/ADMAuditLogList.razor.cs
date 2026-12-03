using Microsoft.JSInterop;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.ADM;
using Restaurant.Domain.ADM;

namespace Restaurant.Web.Pages.ADM;

public partial class ADMAuditLogList(IADMAudit audit, IDbLogger logger, IJSRuntime js) : SecurityPage
{
    private readonly IADMAudit m_Audit = audit;
    private readonly IDbLogger m_Log = logger;
    private readonly IJSRuntime m_Js = js;

    public IList<ADM_AuditLogListDTO> AuditLogs { get; set; } = new List<ADM_AuditLogListDTO>();
    public ADM_AuditLogListDTO? SelectedLog { get; set; }
    public string StatusMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            AuditLogs = await Task.Run(() => m_Audit.GetRecentAuditLogs(300));
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private void View(ADM_AuditLogListDTO log) => SelectedLog = log;
    private void Close() => SelectedLog = null;

    private async Task CopyAsync(ADM_AuditLogListDTO log)
    {
        try
        {
            var text = FormatLog(log);
            await m_Js.InvokeVoidAsync("navigator.clipboard.writeText", text);
            StatusMessage = $"Copied audit log #{log.Id}.";
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            StatusMessage = "Could not copy audit log.";
        }
    }

    private async Task DeleteAsync(ADM_AuditLogListDTO log)
    {
        try
        {
            var confirmed = await m_Js.InvokeAsync<bool>("confirm", $"Delete audit log #{log.Id}?");
            if (!confirmed) return;

            await Task.Run(() => m_Audit.DeleteAuditLog(log.Id));
            if (SelectedLog?.Id == log.Id) SelectedLog = null;
            StatusMessage = $"Deleted audit log #{log.Id}.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            StatusMessage = "Could not delete audit log.";
        }
    }

    private async Task ClearAllAsync()
    {
        try
        {
            var confirmed = await m_Js.InvokeAsync<bool>("confirm", "Delete all audit logs? This cannot be undone.");
            if (!confirmed) return;

            await Task.Run(() => m_Audit.ClearAuditLogs());
            SelectedLog = null;
            StatusMessage = "All audit logs cleared.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            StatusMessage = "Could not clear audit logs.";
        }
    }

    private static string FormatLog(ADM_AuditLogListDTO log)
    {
        return
            $"Time: {log.Timestamp:O}{Environment.NewLine}" +
            $"User: {log.UserId}{Environment.NewLine}" +
            $"Entity: {log.EntityName} ({log.EntityId}){Environment.NewLine}" +
            $"Action: {log.Action}{Environment.NewLine}" +
            $"OldValues: {log.OldValues}{Environment.NewLine}" +
            $"NewValues: {log.NewValues}";
    }
}
