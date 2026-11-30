using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.Domain;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.ORD;

public partial class ORDOrderList(IORDOrder orders, IDbLogger logger) : SecurityPage
{
    private readonly IORDOrder m_Orders = orders;
    private readonly IDbLogger m_Log = logger;

    public IList<ORD_OrderListDTO> OrderList { get; set; } = new List<ORD_OrderListDTO>();
    public string StatusFilter { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try { await LoadAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }

    private async Task LoadAsync() => OrderList = await Task.Run(() => m_Orders.GetAllOrders(StatusFilter));

    private async Task OnStatusChangedAsync(ChangeEventArgs args)
    {
        try
        {
            StatusFilter = args.Value?.ToString() ?? string.Empty;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }
}
