using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.DLV;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.Domain;
using Restaurant.Domain.DLV;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.DLV;

/// <summary>
/// Dispatch board: every delivery order that needs a rider, plus the riders themselves.
/// Inherits <see cref="LivePageBase"/> so the board refreshes every 10 seconds — a rider
/// toggling "Available" in the rider app shows up here without a manual reload.
/// </summary>
public partial class DLVDeliveryBoard(
    IDLVDelivery delivery,
    IORDOrder orders,
    IDbLogger logger,
    IJSRuntime js) : LivePageBase
{
    private readonly IDLVDelivery m_Delivery = delivery;
    private readonly IORDOrder m_Orders = orders;
    private readonly IDbLogger m_Log = logger;
    private readonly IJSRuntime m_Js = js;

    // ── Riders ───────────────────────────────────────────────────────────
    public IList<DLV_DeliveryManListDTO> DeliveryMen { get; set; } = new List<DLV_DeliveryManListDTO>();

    /// <summary>When false, riders marked unavailable are hidden from the assign dropdown.</summary>
    public bool ShowUnavailableRiders { get; set; } = true;

    // ── Ready orders waiting for assignment ──────────────────────────────
    public IList<ORD_OrderListDTO> ReadyOrders { get; set; } = new List<ORD_OrderListDTO>();

    /// <summary>Selected rider per order (orderId → deliveryManId). 0 means "not chosen yet".</summary>
    public Dictionary<int, int> SelectedDeliveryMan { get; set; } = new();

    // ── Orders still in the kitchen (visible, not yet assignable) ────────
    public IList<ORD_OrderListDTO> AwaitingOrders { get; set; } = new List<ORD_OrderListDTO>();

    // ── Active deliveries ────────────────────────────────────────────────
    public IList<ORD_OrderListDTO> ActiveOrders { get; set; } = new List<ORD_OrderListDTO>();
    public int FilterDeliveryManId { get; set; }

    /// <summary>Reassign target per active order (orderId → deliveryManId).</summary>
    public Dictionary<int, int> ReassignTarget { get; set; } = new();

    /// <summary>Status change per active order.</summary>
    public Dictionary<int, OrderStatus> SelectedStatus { get; set; } = new();

    // ── Feedback ─────────────────────────────────────────────────────────
    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }

    /// <summary>Order id currently being written to the database (disables its buttons).</summary>
    public int BusyOrderId { get; set; }

    public IEnumerable<DLV_DeliveryManListDTO> AssignableRiders =>
        ShowUnavailableRiders
            ? DeliveryMen
            : DeliveryMen.Where(r => r.IsAvailable);

    public int IdleRiderCount => DeliveryMen.Count(r => r.IsIdle);

    // ── Lifecycle ────────────────────────────────────────────────────────
    protected override async Task OnInitializedAsync()
    {
        try { await RefreshAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    /// <summary>Called on first render and every 10 seconds by <see cref="LivePageBase"/>.</summary>
    protected override async Task RefreshAsync()
    {
        // Messages are cleared by the actions that set them, not by the timer — otherwise a
        // success toast would disappear before the dispatcher can read it.
        DeliveryMen    = await Task.Run(() => m_Delivery.GetDeliveryMenWithLoad());
        ReadyOrders    = await Task.Run(() => m_Delivery.GetReadyForDeliveryOrders());
        AwaitingOrders = await Task.Run(() => m_Delivery.GetAwaitingDispatchOrders());
        ActiveOrders   = await Task.Run(() => m_Delivery.GetActiveDeliveryOrders(
            FilterDeliveryManId > 0 ? FilterDeliveryManId : null));

        PruneSelections();
    }

    /// <summary>
    /// Keeps the right-edge fade on the dispatch table in sync after every re-render
    /// (the board auto-refreshes every 10 seconds, which replaces the DOM nodes).
    /// </summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        try
        {
            await m_Js.InvokeVoidAsync("rmsDispatchOverflow.init");
        }
        catch (JSException)
        {
            // Prerendering / disconnected circuit — the fade is cosmetic, so ignore it.
        }
    }

    /// <summary>Drops selections that point at orders or riders that no longer exist.</summary>
    private void PruneSelections()
    {
        var readyIds  = ReadyOrders.Select(o => o.Id).ToHashSet();
        var activeIds = ActiveOrders.Select(o => o.Id).ToHashSet();
        var riderIds  = DeliveryMen.Select(r => r.Id).ToHashSet();

        foreach (var id in SelectedDeliveryMan.Keys.ToList())
        {
            if (!readyIds.Contains(id))
            {
                SelectedDeliveryMan.Remove(id);
                continue;
            }

            var rider = SelectedDeliveryMan[id];
            if (rider != 0 && !riderIds.Contains(rider))
                SelectedDeliveryMan[id] = 0;
        }

        foreach (var id in ReassignTarget.Keys.ToList())
        {
            if (!activeIds.Contains(id))
            {
                ReassignTarget.Remove(id);
                continue;
            }

            var rider = ReassignTarget[id];
            if (rider != 0 && !riderIds.Contains(rider))
                ReassignTarget[id] = 0;
        }

        foreach (var id in SelectedStatus.Keys.ToList())
        {
            if (!activeIds.Contains(id)) { SelectedStatus.Remove(id); continue; }

            // Keep the selector in sync with the status the order actually has now.
            var order = ActiveOrders.First(o => o.Id == id);
            if (Enum.TryParse<OrderStatus>(order.OrderStatus, out var current))
                SelectedStatus[id] = current;
        }
    }

    // ── Actions ──────────────────────────────────────────────────────────

    /// <summary>Assigns (or reassigns) a rider. Never calls UpdateOrderStatus — the manager
    /// writes a single status-history row itself.</summary>
    public async Task AssignAsync(int orderId, int? riderIdOverride = null)
    {
        if (BusyOrderId != 0) return;

        SuccessMessage = null;
        ErrorMessage = null;

        var riderId = riderIdOverride ?? SelectedDeliveryMan.GetValueOrDefault(orderId);
        if (riderId <= 0)
        {
            ErrorMessage = "Select a delivery man first.";
            return;
        }

        try
        {
            BusyOrderId = orderId;
            var userName = await CurrentUserNameAsync();

            await Task.Run(() => m_Orders.AssignDeliveryMan(orderId, riderId, userName));

            var rider = DeliveryMen.FirstOrDefault(r => r.Id == riderId);
            SuccessMessage = $"{OrderLabel(orderId)} assigned to {rider?.DisplayName ?? "delivery man"}.";

            SelectedDeliveryMan.Remove(orderId);
            ReassignTarget.Remove(orderId);
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = ex.Message;
        }
        finally { BusyOrderId = 0; }
    }

    /// <summary>Takes the order back from the rider and returns it to the ready pool.</summary>
    public async Task UnassignAsync(int orderId)
    {
        if (BusyOrderId != 0) return;

        SuccessMessage = null;
        ErrorMessage = null;

        try
        {
            BusyOrderId = orderId;
            var userName = await CurrentUserNameAsync();

            await Task.Run(() => m_Orders.UnassignDeliveryMan(orderId, userName, "Returned to dispatch pool"));

            SuccessMessage = $"{OrderLabel(orderId)} returned to the dispatch pool.";
            ReassignTarget.Remove(orderId);
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = ex.Message;
        }
        finally { BusyOrderId = 0; }
    }

    public async Task UpdateStatusAsync(int orderId)
    {
        if (BusyOrderId != 0) return;

        SuccessMessage = null;
        ErrorMessage = null;

        try
        {
            BusyOrderId = orderId;
            var newStatus = SelectedStatus.GetValueOrDefault(orderId, OrderStatus.Delivered);
            var userName = await CurrentUserNameAsync();

            await Task.Run(() => m_Orders.UpdateOrderStatus(orderId, newStatus, userName));

            SuccessMessage = $"{OrderLabel(orderId)} marked {newStatus}.";
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = ex.Message;
        }
        finally { BusyOrderId = 0; }
    }

    public Task OnFilterManChangedAsync(ChangeEventArgs e)
    {
        int.TryParse(e.Value?.ToString(), out var id);
        FilterDeliveryManId = id;
        ReassignTarget.Clear();
        SelectedStatus.Clear();
        return RefreshAsync();
    }

    public void OnRiderSelected(int orderId, ChangeEventArgs e)
    {
        int.TryParse(e.Value?.ToString(), out var id);
        SelectedDeliveryMan[orderId] = id;
    }

    public void OnReassignTargetSelected(int orderId, ChangeEventArgs e)
    {
        int.TryParse(e.Value?.ToString(), out var id);
        ReassignTarget[orderId] = id;
    }

    public void OnStatusSelected(int orderId, ChangeEventArgs e)
    {
        if (Enum.TryParse<OrderStatus>(e.Value?.ToString(), out var status))
            SelectedStatus[orderId] = status;
    }

    // ── Helpers ──────────────────────────────────────────────────────────
    private string OrderLabel(int orderId) =>
        ReadyOrders.Concat(ActiveOrders).Concat(AwaitingOrders)
            .FirstOrDefault(o => o.Id == orderId)?.OrderNumber ?? $"Order #{orderId}";

    /// <summary>Riders that can take the order: available, and not already carrying it.</summary>
    public IEnumerable<DLV_DeliveryManListDTO> RidersFor(ORD_OrderListDTO order) =>
        AssignableRiders.Where(r => r.Id != order.DeliveryManId);

    public static string StatusBadge(string s) => s switch
    {
        "OutForDelivery" => "dvb-badge--violet",
        "Delivered"      => "dvb-badge--green",
        "Completed"      => "dvb-badge--slate",
        "Cancelled"      => "dvb-badge--red",
        "Ready"          => "dvb-badge--green",
        "Preparing"      => "dvb-badge--amber",
        _                => "dvb-badge--blue"
    };

    public static string PayBadge(string s) => s switch
    {
        "Paid"    => "dvb-badge--green",
        "Partial" => "dvb-badge--amber",
        _         => "dvb-badge--red"
    };

    public static readonly OrderStatus[] AllowedStatusChanges = DLV_Dispatch.AllowedStatusChanges;
}
