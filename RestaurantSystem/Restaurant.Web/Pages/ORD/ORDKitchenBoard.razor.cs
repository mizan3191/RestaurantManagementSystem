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

    protected override async Task OnInitializedAsync()
    {
        try { await RefreshAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    protected override async Task RefreshAsync()
    {
        try
        {
            var all = await Task.Run(() => m_Orders.GetAllOrders());
            var active = all.Where(o => o.OrderStatus is "Pending" or "Confirmed" or "Preparing" or "Ready").ToList();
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
                    RecordedOn = full.RecordedOn,
                    TableNo = summary.TableNo,
                    Items = full.Items.ToList()
                });
            }

            Tickets = tickets.OrderBy(t => t.RecordedOn).ToList();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private static OrderStatus? NextStatus(string status) => status switch
    {
        "Pending" => OrderStatus.Confirmed,
        "Confirmed" => OrderStatus.Preparing,
        "Preparing" => OrderStatus.Ready,
        _ => null
    };

    private async Task AdvanceAsync(KitchenTicket ticket)
    {
        try
        {
            var next = NextStatus(ticket.Status);
            if (next is null) return;
            var user = await CurrentUserNameAsync();
            await Task.Run(() => m_Orders.UpdateOrderStatus(ticket.OrderId, next.Value, user));
            Message = $"{ticket.OrderNumber} moved to {next.Value}.";
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            Message = ex.Message;
        }
    }
}

public class KitchenTicket
{
    public int OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime RecordedOn { get; set; }
    public string? TableNo { get; set; }
    public IList<ORD_OrderItem> Items { get; set; } = new List<ORD_OrderItem>();
}
