using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.Domain;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.ORD;

public partial class ORDKitchenBoard(IORDOrder orders, IDbLogger logger) : LivePageBase
{
    private readonly IORDOrder m_Orders = orders;
    private readonly IDbLogger m_Log = logger;

    public IList<KitchenTicket> Tickets { get; set; } = new List<KitchenTicket>();
    public string Message { get; set; } = string.Empty;
    public string StatusFilter { get; set; } = "all";
    public string SearchText { get; set; } = string.Empty;
    public bool IsError { get; set; }
    public bool IsLoading { get; set; }
    public int BusyOrderId { get; set; }

    public int QueueCount => Tickets.Count(t => t.Status is "Pending" or "Confirmed");
    public int CookingCount => Tickets.Count(t => t.Status == "Preparing");
    public int ReadyCount => Tickets.Count(t => t.Status == "Ready");

    public int LongestWaitMinutes => Tickets.Count == 0 ? 0 : Tickets.Max(t => t.WaitMinutes);
    public string LongestWaitLabel => Tickets.Count == 0 ? "—" : ElapsedLabel(LongestWaitMinutes);

    public IReadOnlyList<KitchenTicket> FilteredTickets
    {
        get
        {
            IEnumerable<KitchenTicket> query = Tickets;

            query = StatusFilter switch
            {
                "new" => query.Where(t => t.Status is "Pending" or "Confirmed"),
                "cooking" => query.Where(t => t.Status == "Preparing"),
                "ready" => query.Where(t => t.Status == "Ready"),
                _ => query
            };

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var term = SearchText.Trim();
                query = query.Where(t =>
                    t.OrderNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (t.TableNo?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (t.CustomerName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (t.Phone?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    t.Items.Any(i => i.ItemName.Contains(term, StringComparison.OrdinalIgnoreCase)));
            }

            // FIFO — oldest ticket first so the rail never jumps around.
            return query.OrderBy(t => t.RecordedOn).ToList();
        }
    }

    protected override async Task OnInitializedAsync()
    {
        try { await RefreshAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            IsError = true;
            Message = "Kitchen tickets could not be loaded.";
        }
    }

    protected override async Task RefreshAsync()
    {
        try
        {
            var all = await Task.Run(() => m_Orders.GetAllOrders());
            var active = all
                .Where(o => o.OrderStatus is "Pending" or "Confirmed" or "Preparing" or "Ready")
                .ToList();

            var tickets = new List<KitchenTicket>();

            foreach (var summary in active)
            {
                var full = await Task.Run(() => m_Orders.GetOrder(summary.Id));
                if (full is null) continue;

                tickets.Add(new KitchenTicket
                {
                    OrderId = full.Id,
                    OrderNumber = full.OrderNumber,
                    Status = full.OrderStatus.ToString(),
                    OrderType = full.OrderType,
                    RecordedOn = full.RecordedOn,
                    TableNo = summary.TableNo ?? full.TableName,
                    CustomerName = full.CustomerName,
                    Phone = full.DeliveryPhone ?? full.CustomerPhone,
                    Address = full.DeliveryAddress,
                    PickupTime = full.PickupTime,
                    Notes = full.Notes,
                    TotalAmount = full.TotalAmount,
                    Items = full.Items.ToList()
                });
            }

            Tickets = tickets;

            if (!IsLoading)
                StateHasChanged();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            IsError = true;
            Message = "Kitchen tickets could not be loaded. The board will retry automatically.";
        }
    }

    public async Task ReloadAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        IsError = false;
        Message = string.Empty;
        try
        {
            await RefreshAsync();
        }
        finally
        {
            IsLoading = false;
            StateHasChanged();
        }
    }

    public void ShowAll() => StatusFilter = "all";
    public void ShowNew() => StatusFilter = "new";
    public void ShowCooking() => StatusFilter = "cooking";
    public void ShowReady() => StatusFilter = "ready";

    private async Task AdvanceAsync(KitchenTicket ticket)
    {
        if (BusyOrderId != 0) return;

        var next = NextStatusFor(ticket.Status);
        if (next is null) return;

        BusyOrderId = ticket.OrderId;
        IsError = false;
        Message = string.Empty;
        try
        {
            var user = await CurrentUserNameAsync();
            await Task.Run(() => m_Orders.UpdateOrderStatus(
                ticket.OrderId, next.Value, user, "Updated from Kitchen Display"));

            Message = $"{ticket.OrderNumber} moved to {StatusLabel(next.Value.ToString())}.";
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            IsError = true;
            Message = ex.Message;
        }
        finally
        {
            BusyOrderId = 0;
            StateHasChanged();
        }
    }

    private static OrderStatus? NextStatusFor(string status) => status switch
    {
        "Pending" => OrderStatus.Confirmed,
        "Confirmed" => OrderStatus.Preparing,
        "Preparing" => OrderStatus.Ready,
        _ => null
    };

    public static string ActionLabel(string status) => status switch
    {
        "Pending" => "Accept order",
        "Confirmed" => "Start cooking",
        "Preparing" => "Mark ready",
        _ => "Advance"
    };

    public static string StatusLabel(string status) => status switch
    {
        "OutForDelivery" => "Out for delivery",
        _ => status
    };

    public static string StatusSlug(string status) => status.ToLowerInvariant();

    public static string TypeSlug(OrderType type) => type switch
    {
        OrderType.DineIn => "dinein",
        OrderType.Parcel => "pickup",
        OrderType.Delivery => "delivery",
        _ => "other"
    };

    public static string TypeLabel(OrderType type) => type switch
    {
        OrderType.DineIn => "Dine-in",
        OrderType.Parcel => "Self pickup",
        OrderType.Delivery => "Delivery",
        _ => type.ToString()
    };

    public static string TypeIcon(OrderType type) => type switch
    {
        OrderType.DineIn => "🍽️",
        OrderType.Parcel => "🛍️",
        OrderType.Delivery => "🛵",
        _ => "📦"
    };

    public static string TimerClass(int minutes) => minutes switch
    {
        <= 10 => "kb-timer--fresh",
        <= 20 => "kb-timer--warn",
        _ => "kb-timer--hot"
    };

    public static string ElapsedLabel(int minutes)
    {
        if (minutes < 1) return "just now";
        if (minutes < 60) return $"{minutes} min";
        return $"{minutes / 60}h {minutes % 60:D2}m";
    }
}

public class KitchenTicket
{
    public int OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public OrderType OrderType { get; set; }
    public DateTime RecordedOn { get; set; }
    public string? TableNo { get; set; }
    public string? CustomerName { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public DateTime? PickupTime { get; set; }
    public string? Notes { get; set; }
    public decimal TotalAmount { get; set; }
    public IList<ORD_OrderItem> Items { get; set; } = new List<ORD_OrderItem>();

    public int ItemCount => Items.Sum(i => i.Quantity);

    public int WaitMinutes =>
        Math.Max(0, (int)Math.Floor((DateTime.Now - RecordedOn).TotalMinutes));
}
