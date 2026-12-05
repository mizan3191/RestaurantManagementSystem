using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.DLV;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.DataAccess.Ifaces.PAY;
using Restaurant.Domain;
using Restaurant.Domain.DLV;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.ORD;

public partial class ORDOrderDetail(
    IORDOrder orders,
    IPAYFinance finance,
    IDLVDelivery delivery,
    IDbLogger logger) : SecurityPage
{
    private readonly IORDOrder m_Orders = orders;
    private readonly IPAYFinance m_Finance = finance;
    private readonly IDLVDelivery m_Delivery = delivery;
    private readonly IDbLogger m_Log = logger;

    [SupplyParameterFromQuery(Name = "id")]
    public int Id { get; set; }

    public ORD_Order? Order { get; set; }
    public IList<DLV_DeliveryManListDTO> DeliveryMen { get; set; } = new List<DLV_DeliveryManListDTO>();
    public OrderStatus NewStatus { get; set; } = OrderStatus.Pending;
    public int DeliveryManId { get; set; }
    public decimal PaymentAmount { get; set; }
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;
    public string Message { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            await LoadAsync();
            DeliveryMen = await Task.Run(() => m_Delivery.GetAllDeliveryMen());
            if (Order is not null)
            {
                NewStatus = Order.OrderStatus;
                // Pre-fill the payment box with the outstanding balance so the
                // common case (pay in full) is one click, not a manual entry.
                PaymentAmount = Order.BalanceDue;
            }
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task LoadAsync() => Order = await Task.Run(() => m_Orders.GetOrder(Id));

    private async Task UpdateStatusAsync()
    {
        try
        {
            // Block confirming a self-pickup order that has not been paid
            if (NewStatus == OrderStatus.Confirmed
                && Order is not null
                && Order.PrepaymentRequired
                && Order.PaymentStatus == PaymentStatus.Unpaid)
            {
                Message = "⚠ Cannot confirm: this self-pickup order has not been paid. Record payment first.";
                return;
            }

            var user = await CurrentUserNameAsync();
            await Task.Run(() => m_Orders.UpdateOrderStatus(Id, NewStatus, user));
            Message = "Status updated.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            Message = ex.Message;
        }
    }

    private async Task AssignAsync()
    {
        try
        {
            if (DeliveryManId <= 0) { Message = "Select a delivery man."; return; }

            // Guard here as well as in the manager: an order that is finished or cancelled
            // must not be silently pushed back to OutForDelivery.
            if (Order is not null &&
                !DLV_Dispatch.CanBeAssigned(Order.OrderType.ToString(), Order.OrderStatus.ToString()))
            {
                Message = $"⚠ Cannot assign: this order is {Order.OrderStatus}. Reopen it first.";
                return;
            }

            var user = await CurrentUserNameAsync();

            // AssignDeliveryMan already advances Ready → OutForDelivery and writes the single
            // status-history row. Do not call UpdateOrderStatus here or the history duplicates.
            await Task.Run(() => m_Orders.AssignDeliveryMan(Id, DeliveryManId, user));
            Message = "Delivery man assigned.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            Message = ex.Message;
        }
    }

    private async Task RecordPaymentAsync()
    {
        try
        {
            if (PaymentAmount <= 0) { Message = "Enter a valid amount."; return; }
            var user = await CurrentUserNameAsync();
            await Task.Run(() => m_Finance.RecordPayment(Id, PaymentAmount, PaymentMethod, null, user));
            Message = "Payment recorded.";
            await LoadAsync();
            if (Order is not null) PaymentAmount = Order.BalanceDue;
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            Message = ex.Message;
        }
    }

    /// <summary>Pre-fills the payment box with whatever is still outstanding.</summary>
    private void FillFullAmount()
    {
        if (Order is null) return;

        PaymentAmount = Order.BalanceDue;

        if (PaymentAmount <= 0)
            Message = "⚠ This order is already fully paid.";
    }
}
