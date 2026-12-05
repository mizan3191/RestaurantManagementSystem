using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR.Client;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.CHT;
using Restaurant.Domain.CHT;

namespace Restaurant.Web.Pages.CHT;

public partial class CHTCustomerChat(
    ICHTChat chat,
    IDbLogger logger,
    NavigationManager navigation) : SecurityPage, IAsyncDisposable
{
    private readonly ICHTChat m_Chat = chat;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;

    private HubConnection? m_Hub;
    private CHT_Conversation? m_Conversation;

    public IList<CHT_MessageDTO> Messages { get; set; } = new List<CHT_MessageDTO>();
    public string MessageText { get; set; } = string.Empty;
    public bool IsSending { get; set; }
    public bool IsLoading { get; set; } = true;
    public string? ErrorMessage { get; set; }

    private string m_UserId   = string.Empty;
    private string m_UserName = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            m_UserId   = await CurrentUserIdAsync();
            m_UserName = await CurrentUserNameAsync();

            m_Conversation = await Task.Run(() =>
                m_Chat.GetOrCreateConversation(m_UserId, m_UserName, m_UserName));

            Messages = await Task.Run(() => m_Chat.GetMessages(m_Conversation.Id));

            // Mark staff replies as read
            await Task.Run(() => m_Chat.MarkReadByCustomer(m_Conversation.Id));

            await InitHubAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load chat.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task InitHubAsync()
    {
        m_Hub = new HubConnectionBuilder()
            .WithUrl(m_Navigation.ToAbsoluteUri("/chatHub"))
            .WithAutomaticReconnect()
            .Build();

        // Staff replied to this customer
        m_Hub.On<int, string, string, int, string>(
            "ReceiveStaffReply",
            async (convId, staffName, body, msgId, sentAt) =>
            {
                await InvokeAsync(async () =>
                {
                    if (m_Conversation?.Id != convId) return;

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

                    await Task.Run(() => m_Chat.MarkReadByCustomer(convId));
                    StateHasChanged();
                });
            });

        // Staff read our messages
        m_Hub.On<int>("MessagesRead", (convId) =>
        {
            InvokeAsync(() =>
            {
                foreach (var msg in Messages
                    .Where(m => m.ConversationId == convId
                             && m.Sender == MessageSender.Customer
                             && m.Status == MessageStatus.Sent))
                {
                    msg.Status = MessageStatus.Received;
                }
                StateHasChanged();
                return Task.CompletedTask;
            });
        });

        await m_Hub.StartAsync();
        await m_Hub.SendAsync("JoinCustomer", m_UserId);
    }

    public async Task SendMessageAsync()
    {
        if (string.IsNullOrWhiteSpace(MessageText) || m_Conversation is null) return;

        try
        {
            IsSending = true;
            ErrorMessage = null;
            var body = MessageText.Trim();
            MessageText = string.Empty;

            var msg = await Task.Run(() =>
                m_Chat.SendMessage(m_Conversation.Id, MessageSender.Customer,
                    m_UserId, m_UserName, body, m_UserName));

            Messages.Add(new CHT_MessageDTO
            {
                Id             = msg.Id,
                ConversationId = msg.ConversationId,
                Sender         = MessageSender.Customer,
                SenderName     = m_UserName,
                Body           = body,
                Status         = MessageStatus.Sent,
                RecordedOn     = msg.RecordedOn
            });

            if (m_Hub?.State == HubConnectionState.Connected)
            {
                await m_Hub.SendAsync("CustomerMessage",
                    m_Conversation.Id, m_UserName, body,
                    m_UserId, msg.Id, msg.RecordedOn.ToString("o"));
            }
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(m_UserName, ex.ToString(), CurrentPath);
            ErrorMessage = "Could not send message.";
        }
        finally
        {
            IsSending = false;
        }
    }

    public async Task HandleKeyDownAsync(Microsoft.AspNetCore.Components.Web.KeyboardEventArgs e)
    {
        if (e.Key == "Enter" && !e.ShiftKey)
            await SendMessageAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (m_Hub is not null)
            await m_Hub.DisposeAsync();
    }
}
