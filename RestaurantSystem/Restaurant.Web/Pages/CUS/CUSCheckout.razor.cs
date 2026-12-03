using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.CUS;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.DataAccess.Ifaces.PAY;
using Restaurant.Domain;
using Restaurant.Domain.CUS;
using Restaurant.Domain.ORD;
using Restaurant.Web.Hubs;
using Restaurant.Web.Models;

namespace Restaurant.Web.Pages.CUS;

public partial class CUSCheckout(
    ICUSCustomer customers,
    IORDOrder orders,
    IPAYFinance finance,
    CustomerCart cart,
    NavigationManager navigation,
    IHubContext<KitchenHub> kitchenHub,
    IDbLogger logger) : SecurityPage, IDisposable
{
    private readonly ICUSCustomer m_Customers = customers;
    private readonly IORDOrder m_Orders = orders;
    private readonly IPAYFinance m_Finance = finance;
    private readonly CustomerCart m_Cart = cart;
    private readonly NavigationManager m_Navigation = navigation;
    private readonly IHubContext<KitchenHub> m_KitchenHub = kitchenHub;
    private readonly IDbLogger m_Log = logger;

    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string? Landmark { get; set; }
    public string? Notes { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public bool IsSaving { get; set; }
    public bool IsAuthenticated { get; private set; }

    public CustomerCart Cart => m_Cart;

    public bool CanManageCash { get; private set; }
    public bool CanUnlimitedDiscount { get; private set; }

    public decimal SubTotal => m_Cart.Total;
    public decimal TaxPercent { get; set; } = 5m;
    public decimal DiscountAmount { get; set; }
    public decimal CashReceived { get; set; }

    public decimal MaxDiscountAmount => !CanManageCash
        ? 0m
        : CanUnlimitedDiscount
            ? SubTotal
            : Math.Round(SubTotal * AppConstants.DefaultCashierDiscountPercent / 100m, 2);

    public decimal EffectiveDiscount => Math.Min(Math.Max(0m, DiscountAmount), MaxDiscountAmount);
    public decimal TaxAmount => (SubTotal - EffectiveDiscount) * TaxPercent / 100m;
    public decimal TotalAmount => SubTotal - EffectiveDiscount + TaxAmount;
    public decimal ChangeAmount => Math.Max(0m, CashReceived - TotalAmount);
    public decimal DueAmount => Math.Max(0m, TotalAmount - CashReceived);

    protected override async Task OnInitializedAsync()
    {
        try
        {
            m_Cart.OnChange += OnCartChanged;

            var state = await AuthenticationState.GetAuthenticationStateAsync();
            IsAuthenticated = state.User?.Identity?.IsAuthenticated == true;
            if (!IsAuthenticated) return;

            CanManageCash = await IsInRoleAsync(AppConstants.Admin)
                         || await IsInRoleAsync(AppConstants.Manager)
                         || await IsInRoleAsync(AppConstants.Cashier);
            CanUnlimitedDiscount = await IsInRoleAsync(AppConstants.Admin)
                                || await IsInRoleAsync(AppConstants.Manager);

            if (!CanManageCash)
            {
                TaxPercent = 5m;
                DiscountAmount = 0m;
                CashReceived = 0m;
            }

            var userId = await CurrentUserIdAsync();
            var profile = await Task.Run(() => m_Customers.GetProfile(userId));
            if (profile is not null)
            {
                Phone = profile.Phone;
                Address = profile.Address;
                Landmark = profile.Landmark;
            }
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async void OnCartChanged() => await InvokeAsync(StateHasChanged);

    private async Task ChangeQty(CartLine line, int delta)
    {
        try { m_Cart.ChangeQuantity(line, line.Quantity + delta); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task Remove(CartLine line)
    {
        try { m_Cart.Remove(line); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task PlaceOrderAsync()
    {
        try
        {
            if (!IsAuthenticated)
            {
                m_Navigation.NavigateTo($"{Navigator.Login}?returnUrl={Uri.EscapeDataString(Navigator.CustomerCheckout)}", forceLoad: true);
                return;
            }

            IsSaving = true;
            ErrorMessage = string.Empty;

            if (m_Cart.Lines.Count == 0) { ErrorMessage = "Your cart is empty."; return; }
            if (string.IsNullOrWhiteSpace(Phone)) { ErrorMessage = "Phone is required."; return; }
            if (string.IsNullOrWhiteSpace(Address)) { ErrorMessage = "Delivery address is required."; return; }

            if (TaxPercent < 0m || TaxPercent > 100m)
            { ErrorMessage = "Tax must be between 0% and 100%."; return; }
            if (DiscountAmount < 0m || DiscountAmount > MaxDiscountAmount)
            { ErrorMessage = $"Discount cannot exceed {MaxDiscountAmount:C}."; return; }
            if (CashReceived < 0m)
            { ErrorMessage = "Cash received cannot be negative."; return; }

            var discount = CanManageCash ? EffectiveDiscount : 0m;
            var taxRate = (CanManageCash ? TaxPercent : 5m) / 100m;
            var cash = CanManageCash ? CashReceived : 0m;

            var userId = await CurrentUserIdAsync();
            var userName = await CurrentUserNameAsync();

            await Task.Run(() => m_Customers.SaveProfile(new CUS_CustomerProfile
            {
                UserId = userId,
                Phone = Phone,
                Address = Address,
                Landmark = Landmark,
                IsActive = true,
                RecordedBy = userName,
                RecordedOn = DateTime.Now
            }));

            var order = new ORD_Order
            {
                OrderType = OrderType.Delivery,
                CustomerId = userId,
                Notes = Notes,
                IsActive = true
            };

            var items = m_Cart.Lines.Select(line => new ORD_OrderItem
            {
                ProductId = line.ProductId > 0 ? line.ProductId : null,
                SetMenuId = line.SetMenuId > 0 ? line.SetMenuId : null,
                Quantity = line.Quantity,
                SelectedSizeId = line.SelectedSizeId,
                ItemDiscountAmount = 0m,
                KitchenNote = null,
                IsActive = true
            }).ToList();

            var orderId = await Task.Run(() =>
                m_Orders.CreateOrder(order, items, userName, discountAmount: discount, taxRate: taxRate));

            if (cash > 0m)
            {
                var payAmount = Math.Min(cash, TotalAmount);
                if (payAmount > 0m)
                    await Task.Run(() =>
                        m_Finance.RecordPayment(orderId, payAmount, PaymentMethod.Cash, null, userName));
            }

            var created = await Task.Run(() => m_Orders.GetOrder(orderId));

            await m_KitchenHub.Clients.All.SendAsync("NewOrderAlert",
                created?.OrderNumber ?? string.Empty,
                $"New online delivery order {created?.OrderNumber} received.");

            m_Cart.Clear();
            m_Navigation.NavigateTo($"{Navigator.CustomerTrack}?id={orderId}");
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsSaving = false;
        }
    }

    public void Dispose()
    {
        m_Cart.OnChange -= OnCartChanged;
    }
}
