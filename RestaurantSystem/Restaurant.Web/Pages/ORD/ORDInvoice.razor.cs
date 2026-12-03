using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.DataAccess.Ifaces.PAY;
using Restaurant.Web.Models;

namespace Restaurant.Web.Pages.ORD;

public partial class ORDInvoice(
    IORDOrder orders,
    IPAYFinance finance,
    IJSRuntime jsRuntime,
    IDbLogger logger) : SecurityPage
{
    private readonly IORDOrder m_Orders = orders;
    private readonly IPAYFinance m_Finance = finance;
    private readonly IJSRuntime m_JS = jsRuntime;
    private readonly IDbLogger m_Log = logger;

    [SupplyParameterFromQuery(Name = "id")]
    public int Id { get; set; }

    public InvoiceModel Model { get; set; } = new();
    public bool IsPrinting { get; set; }
    public string Message { get; set; } = string.Empty;
    public string BackUrl { get; set; } = Navigator.OrderList;

    protected override async Task OnInitializedAsync()
    {
        try { await LoadAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task LoadAsync()
    {
        var order = await Task.Run(() => m_Orders.GetOrder(Id));
        if (order is null)
        {
            Model = new InvoiceModel();
            return;
        }

        var isStaff = await IsInRoleAsync(AppConstants.Admin)
                   || await IsInRoleAsync(AppConstants.Manager)
                   || await IsInRoleAsync(AppConstants.Cashier)
                   || await IsInRoleAsync(AppConstants.DeliveryMan);
        if (!isStaff)
        {
            var userId = await CurrentUserIdAsync();
            if (!string.Equals(order.CustomerId, userId, StringComparison.Ordinal))
            {
                Model = new InvoiceModel();
                return;
            }
            BackUrl = $"{Navigator.CustomerTrack}?id={Id}";
        }

        var allPayments = await Task.Run(() => m_Finance.GetAllPayments());
        var payments = allPayments.Where(p => p.OrderId == Id).ToList();
        Model = new InvoiceModel { Order = order, Payments = payments };
    }

    private async Task PrintAsync()
    {
        try
        {
            IsPrinting = true;
            Message = string.Empty;
            await m_JS.InvokeVoidAsync("print");
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            Message = "Print could not be started. Use Ctrl+P instead.";
        }
        finally
        {
            IsPrinting = false;
        }
    }
}
