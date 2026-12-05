using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR.Client;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.CHT;
using Restaurant.Domain.CHT;

namespace Restaurant.Web.Pages.CHT;

public partial class CHTStaffChat(
    ICHTChat chat,
    IDbLogger logger,
    NavigationManager navigation) : SecurityPage, IAsyncDisposable
{
    private readonly ICHTChat m_Chat = chat;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;

    private HubConnection? m_Hub;

    public IList<CHT_ConversationListDTO> Conversations { get; set; } = new List<CHT_ConversationListDTO>();
    public CHT_ConversationListDTO? ActiveConversation { get; set; }
    public IList<CHT_MessageDTO> Messages { get; set; } = new List<CHT_MessageDTO>();

    public string ReplyText { get; set; } = string.Empty;
    public bool IsSending { get; set; }
    public string? ErrorMessage { get; set; }

    private string m_UserId = string.Empty;
    private string m_UserName = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            m_UserId   = await CurrentUserIdAsync();
            m_UserName = await CurrentUserNameAsync();

            await LoadConversationsAsync();
            await InitHubAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task InitHubAsync()
    {
        m_Hub = new HubConnectionBuilder()
            .WithUrl(m_Navigation.ToAbsoluteUri("/chatHub"))
            .WithAutomaticReconnect()
            .Build();

        // A customer sent a message → update conversation list + open messages if active
        m_Hub.On<int, string, string, string, int, string>(
            "ReceiveCustomerMessage",
            async (convId, customerName, body, senderUserId, msgId, sentAt) =>
            {
                await InvokeAsync(async () =>
                {
                    // Refresh conversation list
                    await LoadConversationsAsync();

                    // If this conversation is currently open, append the message
                    if (ActiveConversation?.Id == convId)
                    {
                        Messages.Add(new CHT_MessageDTO
                        {
                            Id             = msgId,
                            ConversationId = convId,
                            Sender         = MessageSender.Customer,
                            SenderName     = customerName,
                            Body           = body,
                            Status         = MessageStatus.Sent,
                            RecordedOn     = DateTime.TryParse(sentAt, out var dt) ? dt : DateTime.Now
                        });
                        await Task.Run(() => m_Chat.MarkReadByStaff(convId));
                        await m_Hub!.SendAsync("MessagesReadByStaff", senderUserId, convId);
                        StateHasChanged();
                    }
                });
            });

        // Another staff member replied → show it in conversation if open
        m_Hub.On<int, string, string, string, int, string>(
            "StaffReplySent",
            async (convId, customerId, staffName, body, msgId, sentAt) =>
            {
                await InvokeAsync(async () =>
                {
                    await LoadConversationsAsync();

                    if (ActiveConversation?.Id == convId && staffName != m_UserName)
                    {
                        Messages.Add(new CHT_MessageDTO
                        {
                            Id             = msgId,
                            ConversationId = convId,
                            Sender         = MessageSender.Staff,
                            SenderName     = staffName,
                            Body           = body,
                            Status         = MessageStatus.Sent,
                            RecordedOn     = DateTime.TryParse(sentAt, out var dt) ? dt : DateTime.Now
                        });
                        StateHasChanged();
                    }
                });
            });

        await m_Hub.StartAsync();
        await m_Hub.SendAsync("JoinStaff");
    }

    private async Task LoadConversationsAsync()
    {
        Conversations = await Task.Run(() => m_Chat.GetAllConversations());
    }

    public async Task OpenConversationAsync(CHT_ConversationListDTO conv)
    {
        ActiveConversation = conv;
        Messages = await Task.Run(() => m_Chat.GetMessages(conv.Id));

        // Mark customer messages as read
        await Task.Run(() => m_Chat.MarkReadByStaff(conv.Id));
        await LoadConversationsAsync();

        // Notify customer their messages were read
        if (m_Hub?.State == HubConnectionState.Connected)
            await m_Hub.SendAsync("MessagesReadByStaff", conv.CustomerId, conv.Id);
    }

    public async Task SendReplyAsync()
    {
        if (string.IsNullOrWhiteSpace(ReplyText) || ActiveConversation is null) return;

        try
        {
            IsSending = true;
            ErrorMessage = null;
            var body = ReplyText.Trim();
            ReplyText = string.Empty;

            var msg = await Task.Run(() =>
                m_Chat.SendMessage(ActiveConversation.Id, MessageSender.Staff,
                    m_UserId, m_UserName, body, m_UserName));

            // Append locally
            Messages.Add(new CHT_MessageDTO
            {
                Id             = msg.Id,
                ConversationId = msg.ConversationId,
                Sender         = MessageSender.Staff,
                SenderName     = m_UserName,
                Body           = body,
                Status         = MessageStatus.Sent,
                RecordedOn     = msg.RecordedOn
            });

            // Broadcast via SignalR
            if (m_Hub?.State == HubConnectionState.Connected)
            {
                await m_Hub.SendAsync("StaffReply",
                    ActiveConversation.Id,
                    ActiveConversation.CustomerId,
                    m_UserName, body, msg.Id,
                    msg.RecordedOn.ToString("o"));
            }

            await LoadConversationsAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(m_UserName, ex.ToString(), CurrentPath);
            ErrorMessage = "Could not send reply.";
        }
        finally
        {
            IsSending = false;
        }
    }

    public async Task HandleKeyDownAsync(Microsoft.AspNetCore.Components.Web.KeyboardEventArgs e)
    {
        if (e.Key == "Enter" && !e.ShiftKey)
            await SendReplyAsync();
    }

    public static string TimeLabel(DateTime dt)
    {
        var diff = DateTime.Now - dt;
        if (diff.TotalMinutes < 1)   return "just now";
        if (diff.TotalHours < 1)     return $"{(int)diff.TotalMinutes}m ago";
        if (diff.TotalDays < 1)      return dt.ToString("h:mm tt");
        return dt.ToString("MMM d");
    }

    public async ValueTask DisposeAsync()
    {
        if (m_Hub is not null)
        {
            await m_Hub.DisposeAsync();
        }
    }
}
