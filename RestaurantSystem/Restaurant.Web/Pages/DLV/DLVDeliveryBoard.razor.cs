using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.DLV;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.Domain;
using Restaurant.Domain.DLV;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.DLV;

public partial class DLVDeliveryBoard(
    IDLVDelivery delivery,
    IORDOrder orders,
    IDbLogger logger) : SecurityPage
{
    private readonly IDLVDelivery m_Delivery = delivery;
    private readonly IORDOrder m_Orders = orders;
    private readonly IDbLogger m_Log = logger;

    // ── Section 1: Ready orders waiting for assignment ────────────────────
    public IList<ORD_OrderListDTO> ReadyOrders { get; set; } = new List<ORD_OrderListDTO>();

    // Selected delivery man per ready order (orderId → deliveryManId)
    public Dictionary<int, int> SelectedDeliveryMan { get; set; } = new();

    // ── Section 2: Assigned orders (active deliveries) ───────────────────
    public IList<DLV_DeliveryManListDTO> DeliveryMen { get; set; } = new List<DLV_DeliveryManListDTO>();
    public IList<ORD_OrderListDTO> AssignedOrders { get; set; } = new List<ORD_OrderListDTO>();
    public int FilterDeliveryManId { get; set; }

    // ── Status change per assigned order ─────────────────────────────────
    public Dictionary<int, OrderStatus> SelectedStatus { get; set; } = new();

    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }

    protected override async Task OnInitializedAsync()
    {
        try { await LoadAllAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task LoadAllAsync()
    {
        DeliveryMen  = await Task.Run(() => m_Delivery.GetAllDeliveryMen());
        ReadyOrders  = await Task.Run(() => m_Delivery.GetReadyForDeliveryOrders());

        // Reset selection map for new ready orders
        foreach (var o in ReadyOrders)
            if (!SelectedDeliveryMan.ContainsKey(o.Id))
                SelectedDeliveryMan[o.Id] = 0;

        await LoadAssignedAsync();
    }

    private async Task LoadAssignedAsync()
    {
        AssignedOrders = FilterDeliveryManId > 0
            ? await Task.Run(() => m_Delivery.GetAssignedOrders(FilterDeliveryManId))
            : new List<ORD_OrderListDTO>();

        // Set default status selector to current status
        foreach (var o in AssignedOrders)
            if (!SelectedStatus.ContainsKey(o.Id))
                SelectedStatus[o.Id] = Enum.TryParse<OrderStatus>(o.OrderStatus, out var s)
                    ? s : OrderStatus.OutForDelivery;
    }

    // ── Assign delivery man to a ready order ─────────────────────────────
    public async Task AssignAsync(int orderId)
    {
        SuccessMessage = null;
        ErrorMessage   = null;
        try
        {
            var manId = SelectedDeliveryMan.GetValueOrDefault(orderId);
            if (manId <= 0) { ErrorMessage = "Select a delivery man first."; return; }

            var userName = await CurrentUserNameAsync();
            await Task.Run(() => m_Orders.AssignDeliveryMan(orderId, manId, userName));
            // Also advance status to OutForDelivery
            await Task.Run(() => m_Orders.UpdateOrderStatus(orderId, OrderStatus.OutForDelivery, userName));

            SuccessMessage = "Delivery man assigned and order marked Out for Delivery.";
            SelectedDeliveryMan.Remove(orderId);
            await LoadAllAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = ex.Message;
        }
    }

    // ── Update status of an assigned order ───────────────────────────────
    public async Task UpdateStatusAsync(int orderId)
    {
        SuccessMessage = null;
        ErrorMessage   = null;
        try
        {
            var newStatus = SelectedStatus.GetValueOrDefault(orderId, OrderStatus.Delivered);
            var userName  = await CurrentUserNameAsync();
            await Task.Run(() => m_Orders.UpdateOrderStatus(orderId, newStatus, userName));
            SuccessMessage = $"Order status updated to {newStatus}.";
            await LoadAllAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = ex.Message;
        }
    }

    public async Task OnFilterManChangedAsync(ChangeEventArgs e)
    {
        int.TryParse(e.Value?.ToString(), out var id);
        FilterDeliveryManId = id;
        SelectedStatus.Clear();
        await LoadAssignedAsync();
    }

    // Only allow advancing to these statuses from the board
    public static readonly OrderStatus[] AllowedStatusChanges =
        [OrderStatus.OutForDelivery, OrderStatus.Delivered, OrderStatus.Completed];
}
