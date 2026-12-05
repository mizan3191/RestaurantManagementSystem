using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.SignalR.Client;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.CHT;
using Restaurant.Domain.CHT;

namespace Restaurant.Web.Shared;

public partial class CustomerChatWidget(
    ICHTChat chat,
    IDbLogger logger,
    NavigationManager navigation,
    AuthenticationStateProvider authState) : ComponentBase, IAsyncDisposable
{
    private readonly ICHTChat m_Chat = chat;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;
    private readonly AuthenticationStateProvider m_AuthState = authState;

    private HubConnection? m_Hub;
    private CHT_Conversation? m_Conversation;

    public bool IsOpen { get; set; }
    public bool IsLoaded { get; set; }
    public bool IsLoading { get; set; }
    public bool IsSending { get; set; }
    public int UnreadCount { get; set; }

    public IList<CHT_MessageDTO> Messages { get; set; } = new List<CHT_MessageDTO>();
    public string MessageText { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }

    private string m_UserId   = string.Empty;
    private string m_UserName = string.Empty;
    private bool m_IsCustomer;

    protected override async Task OnInitializedAsync()
    {
        var state = await m_AuthState.GetAuthenticationStateAsync();
        var user  = state.User;
        m_IsCustomer = user?.IsInRole(AppConstants.Customer) == true;
        if (!m_IsCustomer) return;

        m_UserId   = user!.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
        m_UserName = user.Identity?.Name ?? "Customer";

        await InitHubAsync();
    }

    private async Task InitHubAsync()
    {
        m_Hub = new HubConnectionBuilder()
            .WithUrl(m_Navigation.ToAbsoluteUri("/chatHub"))
            .WithAutomaticReconnect()
            .Build();

        m_Hub.On<int, string, string, int, string>(
            "ReceiveStaffReply",
            async (convId, staffName, body, msgId, sentAt) =>
            {
                await InvokeAsync(async () =>
                {
                    if (m_Conversation is null || m_Conversation.Id != convId) return;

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

                    if (IsOpen)
                        await Task.Run(() => m_Chat.MarkReadByCustomer(convId));
                    else
                        UnreadCount++;

                    StateHasChanged();
                });
            });

        m_Hub.On<int>("MessagesRead", convId =>
        {
            InvokeAsync(() =>
            {
                foreach (var msg in Messages
                    .Where(m => m.ConversationId == convId
                             && m.Sender == MessageSender.Customer
                             && m.Status == MessageStatus.Sent))
                    msg.Status = MessageStatus.Received;

                StateHasChanged();
                return Task.CompletedTask;
            });
        });

        await m_Hub.StartAsync();
        await m_Hub.SendAsync("JoinCustomer", m_UserId);
    }

    public async Task ToggleAsync()
    {
        IsOpen = !IsOpen;

        if (IsOpen && !IsLoaded)
            await LoadChatAsync();
        else if (IsOpen && m_Conversation is not null)
        {
            UnreadCount = 0;
            await Task.Run(() => m_Chat.MarkReadByCustomer(m_Conversation.Id));
        }
    }

    private async Task LoadChatAsync()
    {
        try
        {
            IsLoading = true;
            m_Conversation = await Task.Run(() =>
                m_Chat.GetOrCreateConversation(m_UserId, m_UserName, m_UserName));

            Messages = await Task.Run(() => m_Chat.GetMessages(m_Conversation.Id));
            await Task.Run(() => m_Chat.MarkReadByCustomer(m_Conversation.Id));
            UnreadCount = 0;
            IsLoaded = true;
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(m_UserName, ex.ToString(), "/CHT/Widget");
            ErrorMessage = "Could not load chat.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task SendAsync()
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
                await m_Hub.SendAsync("CustomerMessage",
                    m_Conversation.Id, m_UserName, body,
                    m_UserId, msg.Id, msg.RecordedOn.ToString("o"));
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(m_UserName, ex.ToString(), "/CHT/Widget");
            ErrorMessage = "Could not send message.";
        }
        finally
        {
            IsSending = false;
        }
    }

    public async Task HandleKeyAsync(Microsoft.AspNetCore.Components.Web.KeyboardEventArgs e)
    {
        if (e.Key == "Enter" && !e.ShiftKey)
            await SendAsync();
    }

    public bool ShowWidget => m_IsCustomer;

    public async ValueTask DisposeAsync()
    {
        if (m_Hub is not null)
            await m_Hub.DisposeAsync();
    }
}
