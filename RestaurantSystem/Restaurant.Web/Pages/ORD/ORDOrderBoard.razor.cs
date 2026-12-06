using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.Domain;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.ORD;

public partial class ORDOrderBoard(IORDOrder orders, IDbLogger logger) : SecurityPage
{
    private readonly IORDOrder m_OrderApi = orders;
    private readonly IDbLogger m_Log = logger;
    private IList<ORD_OrderListDTO> m_Rows = new List<ORD_OrderListDTO>();

    [Parameter]
    public bool IsOnline { get; set; }

    public string StatusFilter { get; set; } = "all";
    public string SearchText { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsError { get; set; }
    public bool IsLoading { get; set; }
    public bool IsBusy { get; set; }

    private string BoardLabel => IsOnline ? "Online Orders" : "Counter / POS Orders";

    private IEnumerable<ORD_OrderListDTO> BoardRows =>
        m_Rows.Where(o => o.IsOnlineOrder == IsOnline);

    public IReadOnlyList<ORD_OrderListDTO> FilteredOrders
    {
        get
        {
            IEnumerable<ORD_OrderListDTO> query = BoardRows;

            query = StatusFilter switch
            {
                "active" => query.Where(o => IsActiveStatus(o.OrderStatus)),
                "done" => query.Where(o => IsCompletedStatus(o.OrderStatus)),
                "cancelled" => query.Where(o => o.OrderStatus == nameof(OrderStatus.Cancelled)),
                _ => query
            };

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var term = SearchText.Trim();
                query = query.Where(o =>
                    o.OrderNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (o.CustomerName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (o.DeliveryPhone?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (o.TableNo?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
            }

            return query.OrderByDescending(o => o.RecordedOn).ToList();
        }
    }

    public int TotalCount => BoardRows.Count();
    public int ActiveCount => BoardRows.Count(o => IsActiveStatus(o.OrderStatus));
    public int DoneCount => BoardRows.Count(o => IsCompletedStatus(o.OrderStatus));
    public int CancelledCount => BoardRows.Count(o => o.OrderStatus == nameof(OrderStatus.Cancelled));
    public int TodayCount => BoardRows.Count(o => o.RecordedOn.Date == DateTime.Today);
    public decimal TotalValue => BoardRows
        .Where(o => o.OrderStatus != nameof(OrderStatus.Cancelled))
        .Sum(o => o.TotalAmount);

    protected override Task OnInitializedAsync() => LoadAsync();

    public async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            m_Rows = await Task.Run(() => m_OrderApi.GetAllOrders());
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            IsError = true;
            Message = "Orders could not be loaded. Please try again.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task RefreshAsync()
    {
        Message = string.Empty;
        await LoadAsync();
    }

    public void ShowAll() => StatusFilter = "all";
    public void ShowActive() => StatusFilter = "active";
    public void ShowDone() => StatusFilter = "done";
    public void ShowCancelled() => StatusFilter = "cancelled";

    private async Task AdvanceAsync(int orderId, OrderStatus next)
    {
        if (IsBusy)
            return;

        IsBusy = true;
        try
        {
            var user = await CurrentUserNameAsync();
            var order = m_Rows.FirstOrDefault(o => o.Id == orderId);

            await Task.Run(() => m_OrderApi.UpdateOrderStatus(
                orderId, next, user, $"Updated from {BoardLabel}"));

            IsError = false;
            Message = $"{order?.OrderNumber ?? "Order"} moved to {StatusLabel(next.ToString())}.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            IsError = true;
            Message = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task CancelAsync(int orderId)
    {
        if (IsBusy)
            return;

        IsBusy = true;
        try
        {
            var user = await CurrentUserNameAsync();
            var order = m_Rows.FirstOrDefault(o => o.Id == orderId);

            await Task.Run(() => m_OrderApi.UpdateOrderStatus(
                orderId, OrderStatus.Cancelled, user, $"Cancelled from {BoardLabel}"));

            IsError = false;
            Message = $"{order?.OrderNumber ?? "Order"} cancelled.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            IsError = true;
            Message = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public static bool IsActiveStatus(string status) => status is
        nameof(OrderStatus.Pending) or nameof(OrderStatus.Confirmed) or
        nameof(OrderStatus.Preparing) or nameof(OrderStatus.Ready) or
        nameof(OrderStatus.OutForDelivery);

    public static bool IsCompletedStatus(string status) => status is
        nameof(OrderStatus.Delivered) or nameof(OrderStatus.Completed);

    public static OrderStatus? NextStatusFor(string? orderType, string? status) => status switch
    {
        nameof(OrderStatus.Pending) => OrderStatus.Confirmed,
        nameof(OrderStatus.Confirmed) => OrderStatus.Preparing,
        nameof(OrderStatus.Preparing) => OrderStatus.Ready,
        nameof(OrderStatus.Ready) => orderType == nameof(OrderType.Delivery)
            ? OrderStatus.OutForDelivery
            : OrderStatus.Completed,
        nameof(OrderStatus.OutForDelivery) => OrderStatus.Delivered,
        nameof(OrderStatus.Delivered) => OrderStatus.Completed,
        _ => null
    };

    public static string StatusSlug(string status) => status.ToLowerInvariant();

    public static string PaySlug(string status) => status.ToLowerInvariant();

    public static string StatusLabel(string? status) => status switch
    {
        nameof(OrderStatus.OutForDelivery) => "Out for delivery",
        nameof(OrderStatus.Pending) => "Pending",
        nameof(OrderStatus.Confirmed) => "Confirmed",
        nameof(OrderStatus.Preparing) => "Preparing",
        nameof(OrderStatus.Ready) => "Ready",
        nameof(OrderStatus.Delivered) => "Delivered",
        nameof(OrderStatus.Completed) => "Completed",
        nameof(OrderStatus.Cancelled) => "Cancelled",
        _ => status ?? string.Empty
    };
}
