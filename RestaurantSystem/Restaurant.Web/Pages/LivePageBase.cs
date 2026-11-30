using Microsoft.AspNetCore.Components;

namespace Restaurant.Web.Pages;

/// <summary>SecurityPage + 10-second auto refresh for kitchen and tracking boards.</summary>
public abstract class LivePageBase : SecurityPage, IAsyncDisposable
{
    private CancellationTokenSource? m_Cts;
    protected abstract Task RefreshAsync();

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;

        m_Cts = new CancellationTokenSource();
        var token = m_Cts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
                while (await timer.WaitForNextTickAsync(token))
                    await InvokeAsync(RefreshAsync);
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.ToString()); }
        }, token);

        await Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        m_Cts?.Cancel();
        m_Cts?.Dispose();
        return ValueTask.CompletedTask;
    }
}
