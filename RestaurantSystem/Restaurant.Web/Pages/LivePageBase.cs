using Microsoft.AspNetCore.Components;

namespace Restaurant.Web.Pages;

/// <summary>SecurityPage + 10-second auto refresh for kitchen and tracking boards.</summary>
public abstract class LivePageBase : SecurityPage, IAsyncDisposable
{
    private CancellationTokenSource? m_Cts;
    private readonly SemaphoreSlim m_RefreshGate = new(1, 1);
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
                    await InvokeAsync(RefreshSafelyAsync);
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.ToString()); }
        }, token);

        await Task.CompletedTask;
    }

    private async Task RefreshSafelyAsync()
    {
        if (!await m_RefreshGate.WaitAsync(0))
            return;

        try
        {
            await RefreshAsync();
        }
        finally
        {
            m_RefreshGate.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        m_Cts?.Cancel();
        m_Cts?.Dispose();
        m_RefreshGate.Dispose();
        return ValueTask.CompletedTask;
    }
}
