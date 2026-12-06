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

    // ── Contact / address ─────────────────────────────────────────────────
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string? Landmark { get; set; }
    public string? Notes { get; set; }

    // ── Fulfilment mode ───────────────────────────────────────────────────
    public bool IsPickup { get; set; } = false;
    public DateTime PickupTime { get; set; } = ORD_Fulfillment.EarliestPickupAt(DateTime.Now);

    /// <summary>
    /// Switching to self pickup refreshes the slot so the default can never sit
    /// below the rolling 30-minute kitchen lead while the page stays open.
    /// </summary>
    public void SelectPickup()
    {
        IsPickup = true;
        var earliest = ORD_Fulfillment.EarliestPickupAt(DateTime.Now);
        if (PickupTime < earliest)
            PickupTime = earliest;
    }

    public void SelectDelivery() => IsPickup = false;

    // ── Payment method ────────────────────────────────────────────────────
    /// "Card" or "Mobile" — for self-pickup (COD not allowed)
    public string PickupPaymentMethod { get; set; } = "Card";
    /// "COD" or "Online" — for delivery
    public string DeliveryPaymentMethod { get; set; } = "COD";

    /// Customer must tick this for self-pickup before placing the order
    public bool PickupPaymentAcknowledged { get; set; }

    // ── State ────────────────────────────────────────────────────────────
    public string ErrorMessage { get; set; } = string.Empty;
    public bool IsSaving { get; set; }
    public bool IsAuthenticated { get; private set; }
    public CustomerCart Cart => m_Cart;

    // ── Staff fields ─────────────────────────────────────────────────────
    public bool CanManageCash { get; private set; }
    public bool CanUnlimitedDiscount { get; private set; }
    public decimal TaxPercent { get; set; } = 5m;
    public decimal DiscountAmount { get; set; }
    public decimal CashReceived { get; set; }

    // ── Computed totals ───────────────────────────────────────────────────
    public decimal SubTotal => m_Cart.Total;
    public decimal MaxDiscountAmount => !CanManageCash ? 0m
        : CanUnlimitedDiscount ? SubTotal
        : Math.Round(SubTotal * AppConstants.DefaultCashierDiscountPercent / 100m, 2);
    public decimal EffectiveDiscount  => Math.Min(Math.Max(0m, DiscountAmount), MaxDiscountAmount);
    public decimal TaxAmount          => (SubTotal - EffectiveDiscount) * TaxPercent / 100m;
    public decimal TotalAmount        => SubTotal - EffectiveDiscount + TaxAmount;
    public decimal ChangeAmount       => Math.Max(0m, CashReceived - TotalAmount);
    public decimal DueAmount          => Math.Max(0m, TotalAmount - CashReceived);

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
                TaxPercent     = 5m;
                DiscountAmount = 0m;
                CashReceived   = 0m;
            }

            var userId  = await CurrentUserIdAsync();
            var profile = await Task.Run(() => m_Customers.GetProfile(userId));
            if (profile is not null)
            {
                Phone    = profile.Phone;
                Address  = profile.Address;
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
                m_Navigation.NavigateTo(
                    $"{Navigator.Login}?returnUrl={Uri.EscapeDataString(Navigator.CustomerCheckout)}",
                    forceLoad: true);
                return;
            }

            IsSaving = true;
            ErrorMessage = string.Empty;

            // ── Validation ────────────────────────────────────────────────
            if (m_Cart.Lines.Count == 0)
            { ErrorMessage = "Your cart is empty."; return; }

            if (string.IsNullOrWhiteSpace(Phone))
            { ErrorMessage = "Phone number is required."; return; }

            if (!IsPickup && string.IsNullOrWhiteSpace(Address))
            { ErrorMessage = "Delivery address is required for home delivery."; return; }

            if (IsPickup)
            {
                var earliest = ORD_Fulfillment.EarliestPickupAt(DateTime.Now);
                if (PickupTime < earliest)
                {
                    ErrorMessage = $"Pickup time must be at least {ORD_Fulfillment.MinimumPickupLeadMinutes} minutes from now. Earliest: {earliest:h:mm tt}.";
                    return;
                }
                if (PickupTime > DateTime.Now.AddDays(ORD_Fulfillment.MaxPickupDaysAhead))
                {
                    ErrorMessage = $"Pickup time cannot be more than {ORD_Fulfillment.MaxPickupDaysAhead} days ahead.";
                    return;
                }

                // Staff cash path: cash must cover the total
                if (CanManageCash && CashReceived < TotalAmount)
                { ErrorMessage = "Self-pickup requires full prepayment. Enter the full cash amount received."; return; }

                // Customer online path: must select a payment method and acknowledge
                if (!CanManageCash)
                {
                    if (string.IsNullOrWhiteSpace(PickupPaymentMethod))
                    { ErrorMessage = "Please select a payment method for self-pickup."; return; }

                    if (!PickupPaymentAcknowledged)
                    { ErrorMessage = "Please confirm that you understand payment is required before collecting your order."; return; }
                }
            }

            if (TaxPercent is < 0m or > 100m)
            { ErrorMessage = "Tax must be between 0% and 100%."; return; }
            if (DiscountAmount < 0m || DiscountAmount > MaxDiscountAmount)
            { ErrorMessage = $"Discount cannot exceed {MaxDiscountAmount:C}."; return; }
            if (CashReceived < 0m)
            { ErrorMessage = "Cash received cannot be negative."; return; }

            // ── Build order ───────────────────────────────────────────────
            var userId   = await CurrentUserIdAsync();
            var userName = await CurrentUserNameAsync();

            await Task.Run(() => m_Customers.SaveProfile(new CUS_CustomerProfile
            {
                UserId    = userId,
                Phone     = Phone,
                Address   = Address,
                Landmark  = Landmark,
                IsActive  = true,
                RecordedBy = userName,
                RecordedOn = DateTime.Now
            }));

            var order = new ORD_Order
            {
                OrderType          = IsPickup ? OrderType.Parcel : OrderType.Delivery,
                CustomerId         = userId,
                Notes              = Notes,
                IsActive           = true,
                PlacedOnline       = true,
                PrepaymentRequired = IsPickup,
                PickupTime         = IsPickup ? PickupTime : null,
                DeliveryAddress    = IsPickup ? null : Address,
                DeliveryPhone      = Phone,
                DeliveryLandmark   = IsPickup ? null : Landmark,
            };

            var items = m_Cart.Lines.Select(line => new ORD_OrderItem
            {
                ProductId            = line.ProductId > 0 ? line.ProductId : null,
                SetMenuId            = line.SetMenuId > 0 ? line.SetMenuId : null,
                Quantity             = line.Quantity,
                SelectedSizeId       = line.SelectedSizeId,
                ItemDiscountAmount   = 0m,
                IsActive             = true
            }).ToList();

            var discount = CanManageCash ? EffectiveDiscount : 0m;
            var taxRate  = (CanManageCash ? TaxPercent : 5m) / 100m;
            var cash     = CanManageCash ? CashReceived : 0m;

            var orderId = await Task.Run(() =>
                m_Orders.CreateOrder(order, items, userName,
                    discountAmount: discount, taxRate: taxRate));

            // Record payment for staff cash, or mark online prepayment as completed.
            if (cash > 0m)
            {
                var payAmount = Math.Min(cash, TotalAmount);
                if (payAmount > 0m)
                    await Task.Run(() =>
                        m_Finance.RecordPayment(orderId, payAmount, PaymentMethod.Cash, null, userName));
            }
            else if (IsPickup)
            {
                // Self-pickup is prepaid only - Card and mobile wallets both settle online.
                var reference = $"{PickupPaymentMethod.ToLowerInvariant()}-prepaid";
                await Task.Run(() =>
                    m_Finance.RecordPayment(orderId, TotalAmount, PaymentMethod.Online, reference, userName));
            }
            else if (DeliveryPaymentMethod == "Online")
            {
                // Delivery paid online - no cash collection needed at the door.
                await Task.Run(() =>
                    m_Finance.RecordPayment(orderId, TotalAmount, PaymentMethod.Online, "delivery-prepaid", userName));
            }

            var created = await Task.Run(() => m_Orders.GetOrder(orderId));

            await m_KitchenHub.Clients.All.SendAsync("NewOrderAlert",
                created?.OrderNumber ?? string.Empty,
                IsPickup
                    ? $"New self-pickup order {created?.OrderNumber} — pickup at {PickupTime:h:mm tt}."
                    : $"New delivery order {created?.OrderNumber}.");

            m_Cart.Clear();
            m_Navigation.NavigateTo($"{Navigator.CustomerTrack}?id={orderId}");
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not place your order. Please try again.";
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
