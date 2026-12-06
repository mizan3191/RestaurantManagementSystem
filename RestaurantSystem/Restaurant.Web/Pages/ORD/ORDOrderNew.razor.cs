using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Restaurant.Common;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.DataAccess.Ifaces.PAY;
using Restaurant.Domain;
using Restaurant.Domain.MENU;
using Restaurant.Domain.ORD;
using Restaurant.Domain.PAY;
using Restaurant.Web.Hubs;
using Restaurant.Web.Models;

namespace Restaurant.Web.Pages.ORD;

public partial class ORDOrderNew(
    IMNUCatalog catalog,
    IORDOrder orders,
    IPAYFinance finance,
    IDbLogger logger,
    NavigationManager navigation,
    IHubContext<KitchenHub> kitchenHub,
    UserManager<ApplicationUser> users) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IORDOrder m_Orders = orders;
    private readonly IPAYFinance m_Finance = finance;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;
    private readonly IHubContext<KitchenHub> m_KitchenHub = kitchenHub;
    private readonly UserManager<ApplicationUser> m_Users = users;

    private static readonly PaymentMethod[] s_PaymentModes =
    {
        PaymentMethod.Cash,
        PaymentMethod.Card,
        PaymentMethod.Online
    };

    public OrderType SelectedOrderType { get; set; } = OrderType.DineIn;
    public int TableId { get; set; }
    public string CustomerEmail { get; set; } = string.Empty;
    public string DeliveryPhone { get; set; } = string.Empty;
    public string DeliveryAddress { get; set; } = string.Empty;
    public string DeliveryLandmark { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public int SelectedDiscountId { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public string LiveMessage { get; set; } = string.Empty;
    public bool IsSaving { get; set; }

    public PaymentMethod SelectedPaymentMethod { get; set; } = PaymentMethod.Cash;
    public bool CollectPayment { get; set; } = true;
    public decimal? TenderedAmount { get; set; }

    public IList<MNU_ProductListDTO> Products { get; set; } = new List<MNU_ProductListDTO>();
    public IList<MNU_ProductSize> AllSizes { get; set; } = new List<MNU_ProductSize>();
    public IList<ORD_Table> Tables { get; set; } = new List<ORD_Table>();
    public IList<PAY_DiscountListDTO> Discounts { get; set; } = new List<PAY_DiscountListDTO>();
    public List<POSLine> Lines { get; set; } = new() { new POSLine() };

    public IReadOnlyList<PaymentMethod> PaymentModes => s_PaymentModes;

    public int LineCount => Lines.Count(l => l.ProductId > 0);
    public int ItemCount => Lines.Where(l => l.ProductId > 0).Sum(l => Math.Max(1, l.Quantity));

    public decimal SubTotal => Lines.Sum(LineTotal);
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount => (SubTotal - DiscountAmount) * 0.05m;
    public decimal TotalAmount => SubTotal - DiscountAmount + TaxAmount;

    public decimal ChangeAmount => SelectedPaymentMethod == PaymentMethod.Cash && TenderedAmount.HasValue
        ? Math.Max(0m, TenderedAmount.Value - TotalAmount)
        : 0m;

    public string TypeSlug => SelectedOrderType switch
    {
        OrderType.Parcel => "parcel",
        OrderType.Delivery => "delivery",
        _ => "dinein"
    };

    protected override async Task OnInitializedAsync()
    {
        try
        {
            Products = await Task.Run(() => m_Catalog.GetAllProducts());
            Tables = await Task.Run(() => m_Catalog.GetAllTables());
            Discounts = await Task.Run(() => m_Finance.GetAllDiscounts());

            // One sequential query: parallel Task.Run calls would share the scoped DbContext.
            AllSizes = await Task.Run(() => m_Catalog.GetAllProductSizes());
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    // ── Labels / helpers ─────────────────────────────────────────────
    private static string TypeLabel(OrderType type) => type switch
    {
        OrderType.Parcel => "Self Pickup",
        OrderType.Delivery => "Home Delivery",
        _ => "Dine In"
    };

    private static string TypeHint(OrderType type) => type switch
    {
        OrderType.Parcel => "Guest collects at the counter",
        OrderType.Delivery => "Send a rider to the address",
        _ => "Seated guest at a table"
    };

    private static string TypeIcon(OrderType type) => type switch
    {
        OrderType.Parcel => "🥡",
        OrderType.Delivery => "🛵",
        _ => "🍽️"
    };

    private static string PaymentLabel(PaymentMethod method) => method switch
    {
        PaymentMethod.Card => "Card",
        PaymentMethod.Online => "Online",
        PaymentMethod.Split => "Split",
        _ => "Cash"
    };

    private static string PaymentIcon(PaymentMethod method) => method switch
    {
        PaymentMethod.Card => "💳",
        PaymentMethod.Online => "📱",
        PaymentMethod.Split => "🧾",
        _ => "💵"
    };

    private MNU_ProductListDTO? ProductFor(POSLine line) =>
        line.ProductId > 0 ? Products.FirstOrDefault(p => p.Id == line.ProductId) : null;

    private static bool IsProductAvailable(MNU_ProductListDTO product) =>
        MNU_Availability.IsAvailableAt(product.AvailableFrom, product.AvailableTo, DateTime.Now.TimeOfDay);

    private decimal LineUnitPrice(POSLine line)
    {
        var price = ProductFor(line)?.Price ?? 0m;
        var extra = AllSizes.FirstOrDefault(s => s.Id == line.SelectedSizeId)?.AdditionalPrice ?? 0m;
        return price + extra;
    }

    private decimal LineTotal(POSLine line) => LineUnitPrice(line) * Math.Max(1, line.Quantity);

    // ── Interactions ─────────────────────────────────────────────────
    private void SelectOrderType(OrderType type)
    {
        SelectedOrderType = type;
        ErrorMessage = string.Empty;
    }

    private void SelectPaymentMethod(PaymentMethod method)
    {
        SelectedPaymentMethod = method;
        CollectPayment = true;
        ErrorMessage = string.Empty;
        if (method != PaymentMethod.Cash)
            TenderedAmount = null;
    }

    private void ToggleCollectPayment()
    {
        CollectPayment = !CollectPayment;
        ErrorMessage = string.Empty;
        if (!CollectPayment)
            TenderedAmount = null;
    }

    private void UseExactCash() => TenderedAmount = Math.Round(TotalAmount, 2);

    private void AddLine() => Lines.Add(new POSLine());

    private void RemoveLine(POSLine line)
    {
        if (Lines.Count > 1) Lines.Remove(line);
    }

    private void ChangeQuantity(POSLine line, int delta)
    {
        line.Quantity = Math.Max(1, line.Quantity + delta);
    }

    private async Task OnDiscountChangedAsync(ChangeEventArgs args)
    {
        try
        {
            int.TryParse(args.Value?.ToString(), out var id);
            SelectedDiscountId = id;
            var role = await CurrentRoleAsync();
            DiscountAmount = id > 0
                ? await Task.Run(() => m_Finance.CalculateDiscount(id, SubTotal, role, "pos"))
                : 0m;
        }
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
            IsSaving = true;
            ErrorMessage = string.Empty;
            LiveMessage = string.Empty;

            // ── Basic guards ──────────────────────────────────────────
            if (Lines.All(l => l.ProductId <= 0))
            {
                ErrorMessage = "Add at least one item before placing the order.";
                return;
            }

            var nowTime = DateTime.Now.TimeOfDay;
            var unavailable = Lines
                .Where(l => l.ProductId > 0)
                .Select(ProductFor)
                .Where(p => p is not null && !IsProductAvailable(p!))
                .Select(p => p!.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (unavailable.Count > 0)
            {
                ErrorMessage = $"Not available right now: {string.Join(", ", unavailable)}. Remove or replace these items.";
                return;
            }

            if (SelectedOrderType == OrderType.DineIn && TableId <= 0)
            {
                ErrorMessage = "Please select a table for a dine-in order.";
                return;
            }

            string? customerId = null;
            if (SelectedOrderType == OrderType.Delivery)
            {
                var email = CustomerEmail.Trim();
                if (string.IsNullOrWhiteSpace(email))
                {
                    ErrorMessage = "Enter the registered customer email for this delivery.";
                    return;
                }

                var customer = await m_Users.FindByEmailAsync(email)
                               ?? await m_Users.FindByNameAsync(email);
                if (customer is null)
                {
                    ErrorMessage = $"No registered customer found for “{email}”. Ask the guest to create an account first.";
                    return;
                }

                customerId = customer.Id;

                if (string.IsNullOrWhiteSpace(DeliveryAddress))
                {
                    ErrorMessage = "A delivery address is required.";
                    return;
                }
            }

            if (CollectPayment && SelectedPaymentMethod == PaymentMethod.Cash
                && TenderedAmount.HasValue && TenderedAmount.Value < TotalAmount)
            {
                ErrorMessage = $"Cash received ({TenderedAmount.Value:C}) is less than the total ({TotalAmount:C}).";
                return;
            }

            // ── Persist ───────────────────────────────────────────────
            var role = await CurrentRoleAsync();
            if (SelectedDiscountId > 0)
                DiscountAmount = await Task.Run(() =>
                    m_Finance.CalculateDiscount(SelectedDiscountId, SubTotal, role, "pos"));

            var userName = await CurrentUserNameAsync();
            var order = new ORD_Order
            {
                OrderType = SelectedOrderType,
                TableId = SelectedOrderType == OrderType.DineIn && TableId > 0 ? TableId : null,
                CustomerId = customerId,
                Notes = Notes,
                DiscountAmount = DiscountAmount,
                DeliveryAddress = SelectedOrderType == OrderType.Delivery ? DeliveryAddress.Trim() : null,
                DeliveryPhone = SelectedOrderType == OrderType.Delivery ? DeliveryPhone.Trim() : null,
                DeliveryLandmark = SelectedOrderType == OrderType.Delivery ? DeliveryLandmark.Trim() : null,
                IsActive = true
            };

            var items = Lines
                .Where(l => l.ProductId > 0)
                .Select(l => new ORD_OrderItem
                {
                    ProductId = l.ProductId,
                    Quantity = Math.Max(1, l.Quantity),
                    SelectedSizeId = l.SelectedSizeId > 0 ? l.SelectedSizeId : null,
                    KitchenNote = l.KitchenNote,
                    ItemDiscountAmount = 0m,
                    IsActive = true
                }).ToList();

            var orderId = await Task.Run(() =>
                m_Orders.CreateOrder(order, items, userName, discountAmount: DiscountAmount));

            // ── Payment ───────────────────────────────────────────────
            if (CollectPayment && TotalAmount > 0m)
            {
                try
                {
                    var transactionId = SelectedPaymentMethod is PaymentMethod.Card or PaymentMethod.Online
                        ? $"POS-{Guid.NewGuid():N}"[..14].ToUpperInvariant()
                        : null;

                    await Task.Run(() => m_Finance.RecordPayment(
                        orderId, TotalAmount, SelectedPaymentMethod, transactionId, userName));

                    LiveMessage = $"{PaymentLabel(SelectedPaymentMethod)} payment of {TotalAmount:C} recorded.";
                }
                catch (Exception payEx)
                {
                    // The order exists; do not hide it from the user because of a payment hiccup.
                    m_Log.CriticalEntry(userName, payEx.ToString(), CurrentPath);
                    LiveMessage = "Order placed, but the payment could not be recorded. Collect it from the order page.";
                }
            }

            var created = await Task.Run(() => m_Orders.GetOrder(orderId));
            await m_KitchenHub.Clients.All.SendAsync("NewOrderAlert",
                created?.OrderNumber ?? string.Empty,
                $"New {TypeLabel(SelectedOrderType)} order {created?.OrderNumber ?? string.Empty}");

            m_Navigation.NavigateTo($"{Navigator.OrderDetail}?id={orderId}");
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

    private async Task<string> CurrentRoleAsync()
    {
        var state = await AuthenticationState.GetAuthenticationStateAsync();
        var user = state.User;
        if (user?.IsInRole(AppConstants.Admin) == true) return AppConstants.Admin;
        if (user?.IsInRole(AppConstants.Manager) == true) return AppConstants.Manager;
        if (user?.IsInRole(AppConstants.Cashier) == true) return AppConstants.Cashier;
        return AppConstants.Customer;
    }
}
