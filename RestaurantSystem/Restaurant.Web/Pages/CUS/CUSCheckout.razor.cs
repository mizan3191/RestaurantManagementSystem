using Microsoft.AspNetCore.SignalR;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.CUS;
using Restaurant.DataAccess.Ifaces.ORD;
using Restaurant.Domain;
using Restaurant.Domain.CUS;
using Restaurant.Domain.ORD;
using Restaurant.Web.Hubs;
using Restaurant.Web.Models;

namespace Restaurant.Web.Pages.CUS;

public partial class CUSCheckout(
    ICUSCustomer customers,
    IORDOrder orders,
    CustomerCart cart,
    Microsoft.AspNetCore.Components.NavigationManager navigation,
    IHubContext<KitchenHub> kitchenHub,
    IDbLogger logger) : SecurityPage
{
    private readonly ICUSCustomer m_Customers = customers;
    private readonly IORDOrder m_Orders = orders;
    private readonly CustomerCart m_Cart = cart;
    private readonly Microsoft.AspNetCore.Components.NavigationManager m_Navigation = navigation;
    private readonly IHubContext<KitchenHub> m_KitchenHub = kitchenHub;
    private readonly IDbLogger m_Log = logger;

    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string? Landmark { get; set; }
    public string? Notes { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public bool IsSaving { get; set; }

    public CustomerCart Cart => m_Cart;
    public decimal TaxAmount => m_Cart.Total * 0.05m;
    public decimal TotalAmount => m_Cart.Total + TaxAmount;

    protected override async Task OnInitializedAsync()
    {
        try
        {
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
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }

    private async Task ChangeQty(CartLine line, int delta)
    {
        try { m_Cart.ChangeQuantity(line, line.Quantity + delta); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }

    private async Task Remove(CartLine line)
    {
        try { m_Cart.Remove(line); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }

    private async Task PlaceOrderAsync()
    {
        try
        {
            IsSaving = true;
            ErrorMessage = string.Empty;

            if (m_Cart.Lines.Count == 0) { ErrorMessage = "Your cart is empty."; return; }
            if (string.IsNullOrWhiteSpace(Phone)) { ErrorMessage = "Phone is required."; return; }
            if (string.IsNullOrWhiteSpace(Address)) { ErrorMessage = "Delivery address is required."; return; }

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

            var orderId = await Task.Run(() => m_Orders.CreateOrder(order, items, userName));
            var created = await Task.Run(() => m_Orders.GetOrder(orderId));

            await m_KitchenHub.Clients.All.SendAsync("NewOrderAlert",
                created?.OrderNumber ?? string.Empty,
                $"New online delivery order {created?.OrderNumber} received.");

            m_Cart.Clear();
            m_Navigation.NavigateTo($"{Navigator.CustomerTrack}?id={orderId}");
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsSaving = false;
        }
    }
}
