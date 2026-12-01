using Microsoft.JSInterop;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.ADM;
using Restaurant.Domain.ADM;

namespace Restaurant.Web.Pages.ADM;

public partial class ADMErrorLogList(IADMErrorLog errorLogs, IDbLogger logger, IJSRuntime js) : SecurityPage
{
    private readonly IADMErrorLog m_ErrorLogs = errorLogs;
    private readonly IDbLogger m_Log = logger;
    private readonly IJSRuntime m_Js = js;

    public IList<ADM_ErrorLogListDTO> ErrorLogs { get; set; } = new List<ADM_ErrorLogListDTO>();
    public ADM_ErrorLogListDTO? SelectedLog { get; set; }
    public string StatusMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            ErrorLogs = await Task.Run(() => m_ErrorLogs.GetRecentErrorLogs(300));
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private void View(ADM_ErrorLogListDTO log) => SelectedLog = log;
    private void Close() => SelectedLog = null;

    private async Task CopyAsync(ADM_ErrorLogListDTO log)
    {
        try
        {
            var text = FormatLog(log);
            await m_Js.InvokeVoidAsync("navigator.clipboard.writeText", text);
            StatusMessage = $"Copied error #{log.Id}.";
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            StatusMessage = "Could not copy error.";
        }
    }

    private async Task DeleteAsync(ADM_ErrorLogListDTO log)
    {
        try
        {
            var confirmed = await m_Js.InvokeAsync<bool>("confirm", $"Delete error log #{log.Id}?");
            if (!confirmed) return;

            await Task.Run(() => m_ErrorLogs.DeleteErrorLog(log.Id));
            if (SelectedLog?.Id == log.Id) SelectedLog = null;
            StatusMessage = $"Deleted error #{log.Id}.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            StatusMessage = "Could not delete error.";
        }
    }

    private async Task ClearAllAsync()
    {
        try
        {
            var confirmed = await m_Js.InvokeAsync<bool>("confirm", "Delete all error logs? This cannot be undone.");
            if (!confirmed) return;

            await Task.Run(() => m_ErrorLogs.ClearErrorLogs());
            SelectedLog = null;
            StatusMessage = "All error logs cleared.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            StatusMessage = "Could not clear error logs.";
        }
    }

    private static string FormatLog(ADM_ErrorLogListDTO log)
    {
        return
            $"Time: {log.CreatedAt:O}{Environment.NewLine}" +
            $"User: {log.UserName}{Environment.NewLine}" +
            $"Path: {log.RequestPath}{Environment.NewLine}" +
            $"Message: {log.Message}{Environment.NewLine}" +
            $"InnerException: {log.InnerException}{Environment.NewLine}" +
            $"Stack/Raw:{Environment.NewLine}{log.StackTrace}";
    }
}
