using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR;
using Restaurant.Common;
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
    IHubContext<KitchenHub> kitchenHub) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IORDOrder m_Orders = orders;
    private readonly IPAYFinance m_Finance = finance;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;
    private readonly IHubContext<KitchenHub> m_KitchenHub = kitchenHub;

    public OrderType SelectedOrderType { get; set; } = OrderType.DineIn;
    public int TableId { get; set; }
    public string CustomerId { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public int SelectedDiscountId { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public string LiveMessage { get; set; } = string.Empty;
    public bool IsSaving { get; set; }

    public IList<MNU_ProductListDTO> Products { get; set; } = new List<MNU_ProductListDTO>();
    public IList<MNU_SetMenuListDTO> SetMenus { get; set; } = new List<MNU_SetMenuListDTO>();
    public IList<MNU_ProductSize> AllSizes { get; set; } = new List<MNU_ProductSize>();
    public IList<ORD_Table> Tables { get; set; } = new List<ORD_Table>();
    public IList<PAY_DiscountListDTO> Discounts { get; set; } = new List<PAY_DiscountListDTO>();
    public List<POSLine> Lines { get; set; } = new() { new POSLine() };

    public decimal SubTotal => Lines.Sum(line =>
    {
        var price = line.ProductId > 0
            ? Products.FirstOrDefault(p => p.Id == line.ProductId)?.Price ?? 0m
            : SetMenus.FirstOrDefault(s => s.Id == line.SetMenuId)?.Price ?? 0m;
        var extra = AllSizes.FirstOrDefault(s => s.Id == line.SelectedSizeId)?.AdditionalPrice ?? 0m;
        return (price + extra) * line.Quantity;
    });

    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount => (SubTotal - DiscountAmount) * 0.05m;
    public decimal TotalAmount => SubTotal - DiscountAmount + TaxAmount;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            Products = await Task.Run(() => m_Catalog.GetAllProducts());
            SetMenus = await Task.Run(() => m_Catalog.GetAllSetMenus());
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

    private void AddLine() => Lines.Add(new POSLine());

    private void RemoveLine(POSLine line)
    {
        if (Lines.Count > 1) Lines.Remove(line);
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

            if (Lines.All(l => l.ProductId <= 0 && l.SetMenuId <= 0))
            {
                ErrorMessage = "Add at least one item.";
                return;
            }

            var nowTime = DateTime.Now.TimeOfDay;
            var unavailable = Lines
                .Where(l => l.ProductId > 0)
                .Select(l => Products.FirstOrDefault(p => p.Id == l.ProductId))
                .Where(p => p is not null &&
                            !MNU_Availability.IsAvailableAt(p.AvailableFrom, p.AvailableTo, nowTime))
                .Select(p => p!.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (unavailable.Count > 0)
            {
                ErrorMessage = $"Not available right now: {string.Join(", ", unavailable)}. Remove or replace these items.";
                return;
            }

            var role = await CurrentRoleAsync();
            if (SelectedDiscountId > 0)
                DiscountAmount = await Task.Run(() =>
                    m_Finance.CalculateDiscount(SelectedDiscountId, SubTotal, role, "pos"));

            var userName = await CurrentUserNameAsync();
            var order = new ORD_Order
            {
                OrderType = SelectedOrderType,
                TableId = SelectedOrderType == OrderType.DineIn && TableId > 0 ? TableId : null,
                CustomerId = SelectedOrderType == OrderType.Delivery ? CustomerId : null,
                Notes = Notes,
                DiscountAmount = DiscountAmount,
                IsActive = true
            };

            var items = Lines
                .Where(l => l.ProductId > 0 || l.SetMenuId > 0)
                .Select(l => new ORD_OrderItem
                {
                    ProductId = l.ProductId > 0 ? l.ProductId : null,
                    SetMenuId = l.SetMenuId > 0 ? l.SetMenuId : null,
                    Quantity = Math.Max(1, l.Quantity),
                    SelectedSizeId = l.SelectedSizeId > 0 ? l.SelectedSizeId : null,
                    KitchenNote = l.KitchenNote,
                    ItemDiscountAmount = 0m,
                    IsActive = true
                }).ToList();

            var orderId = await Task.Run(() =>
                m_Orders.CreateOrder(order, items, userName, discountAmount: DiscountAmount));
            var created = await Task.Run(() => m_Orders.GetOrder(orderId));

            LiveMessage = $"New order {created?.OrderNumber} sent to kitchen.";
            await m_KitchenHub.Clients.All.SendAsync("NewOrderAlert",
                created?.OrderNumber ?? string.Empty, LiveMessage);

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
