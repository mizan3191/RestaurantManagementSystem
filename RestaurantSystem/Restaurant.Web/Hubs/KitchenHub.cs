using Microsoft.AspNetCore.SignalR;

namespace Restaurant.Web.Hubs;

/// <summary>Real-time KOT / new online-order alerts.</summary>
public class KitchenHub : Hub
{
    public async Task SendNewOrder(string orderNumber, string message)
    {
        await Clients.All.SendAsync("NewOrderAlert", orderNumber, message);
    }
}
