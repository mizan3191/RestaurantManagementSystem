using Microsoft.AspNetCore.SignalR;

namespace Restaurant.Web.Hubs;

/// <summary>
/// Real-time chat hub.
/// Groups:
///   "staff"               — all logged-in staff members
///   "customer_{userId}"   — the specific customer's circuit
/// </summary>
public class ChatHub : Hub
{
    public async Task JoinStaff()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, "staff");
    }

    public async Task JoinCustomer(string customerId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"customer_{customerId}");
    }

    /// <summary>Customer sends a message → broadcast to staff group.</summary>
    public async Task CustomerMessage(int conversationId, string customerName,
        string body, string senderUserId, int messageId, string sentAt)
    {
        await Clients.Group("staff").SendAsync("ReceiveCustomerMessage",
            conversationId, customerName, body, senderUserId, messageId, sentAt);
    }

    /// <summary>Staff sends a reply → deliver to that customer only.</summary>
    public async Task StaffReply(int conversationId, string customerId,
        string staffName, string body, int messageId, string sentAt)
    {
        await Clients.Group($"customer_{customerId}").SendAsync("ReceiveStaffReply",
            conversationId, staffName, body, messageId, sentAt);

        // Also notify all other staff so they see the reply in real time
        await Clients.Group("staff").SendAsync("StaffReplySent",
            conversationId, customerId, staffName, body, messageId, sentAt);
    }

    /// <summary>Notify staff that unread count changed.</summary>
    public async Task ConversationUpdated(int conversationId, int unreadByStaff)
    {
        await Clients.Group("staff").SendAsync("ConversationUpdated",
            conversationId, unreadByStaff);
    }

    /// <summary>Notify customer that their messages were read.</summary>
    public async Task MessagesReadByStaff(string customerId, int conversationId)
    {
        await Clients.Group($"customer_{customerId}").SendAsync("MessagesRead", conversationId);
    }
}
