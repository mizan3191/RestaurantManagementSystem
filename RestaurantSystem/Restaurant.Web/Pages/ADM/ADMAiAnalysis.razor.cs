using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Restaurant.Common;
using Restaurant.Web.Pages;
using Restaurant.Web.Services;
using AiTable = Restaurant.Common.AiTable;

namespace Restaurant.Web.Pages.ADM;

public partial class ADMAiAnalysis : SecurityPage
{
    [Inject] private IAiAnalyticsService Ai { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private readonly List<ChatMessage> m_Messages = new();
    private string m_Question = string.Empty;
    private bool m_IsBusy;
    private string m_UserName = "admin";

    public IReadOnlyList<ChatMessage> Messages => m_Messages;
    public string Question
    {
        get => m_Question;
        set => m_Question = value;
    }
    public bool IsBusy => m_IsBusy;

    public static readonly IReadOnlyList<string> Suggestions = new[]
    {
        "গত ৭ দিনে কত টাকা বিক্রি হলো, কতটি অর্ডার?",
        "এখন কত অর্ডার পেন্ডিং, কত রেডি, কত ডেলিভারির পথে?",
        "আজকের বাজার কত টাকা, গত ৭ দিনে কত?",
        "এই মাসে লাভ কত?",
        "সবচেয়ে বেশি বিক্রি হওয়া ৫টি খাবার কোনগুলো?",
        "Biryani কত প্লেট বিক্রি হয়েছে?",
        "কোন এলাকা থেকে সবচেয়ে বেশি অর্ডার আসে?",
        "কোন কাস্টমার সবচেয়ে বেশি অর্ডার করেছে, কে বেশি বাতিল করেছে?",
        "এখন কোন খাবার পাওয়া যাচ্ছে?",
        "কতটি টেবিল খালি, কতটি ব্যস্ত?"
    };

    protected override async Task OnInitializedAsync()
    {
        m_UserName = await CurrentUserNameAsync();
        if (string.IsNullOrWhiteSpace(m_UserName)) m_UserName = "admin";

        m_Messages.Add(new ChatMessage
        {
            IsUser = false,
            Text = "আসসালামু আলাইকুম। আমি ARVEX-এর read-only বিশ্লেষণ সহকারী। " +
                   "আমি সরাসরি ডেটাবেস থেকে অর্ডার, বিক্রি, খরচ, লাভ, টেবিল, কাস্টমার ও মেনু সম্পর্কে উত্তর দিই " +
                   "— বাংলা, English বা Banglish-এ লিখতে পারেন।\n\n" +
                   "আমি কোনো ডেটা বদলাই না এবং কাস্টমারের ফোন/ঠিকানা দেখাই না। " +
                   "নিচের যেকোনো প্রশ্নে ক্লিক করে শুরু করুন।",
            Tool = "Welcome"
        });
    }

    private async Task OnKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key != "Enter" || args.ShiftKey) return;
        await AskAsync();
    }

    private async Task AskSuggestionAsync(string text)
    {
        if (m_IsBusy) return;
        m_Question = text;
        await AskAsync();
    }

    private async Task AskAsync()
    {
        var text = (m_Question ?? string.Empty).Trim();
        if (m_IsBusy || text.Length == 0) return;

        m_IsBusy = true;
        m_Question = string.Empty;
        m_Messages.Add(new ChatMessage { IsUser = true, Text = text });
        StateHasChanged();
        await ScrollToEndAsync();

        try
        {
            var reply = await Ai.AskAsync(text, m_UserName);
            m_Messages.Add(new ChatMessage
            {
                IsUser = false,
                Text = reply.Answer,
                Tables = reply.Tables,
                Note = reply.Note,
                Tool = reply.Tool,
                ElapsedMs = reply.ElapsedMs,
                IsRefused = reply.Refused,
                UsedProvider = reply.UsedProvider
            });
        }
        catch (Exception)
        {
            m_Messages.Add(new ChatMessage
            {
                IsUser = false,
                Text = "দুঃখিত, একটি অপ্রত্যাশিত সমস্যা হয়েছে। আবার চেষ্টা করুন।",
                Tool = "Error",
                IsRefused = true
            });
        }
        finally
        {
            m_IsBusy = false;
            StateHasChanged();
            await ScrollToEndAsync();
        }
    }

    /// <summary>Splits a reply into paragraphs so blank lines keep their spacing.</summary>
    public static IReadOnlyList<string> Lines(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return Array.Empty<string>();
        return text
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToList();
    }

    private async Task ScrollToEndAsync()
    {
        try
        {
            await Task.Yield();
            await Js.InvokeVoidAsync("rmsAiScroll", "ai-chat-scroll");
        }
        catch
        {
            // Scrolling is cosmetic — never break the answer because of it.
        }
    }

    private async Task ClearAsync()
    {
        m_Messages.Clear();
        m_Question = string.Empty;
        m_Messages.Add(new ChatMessage
        {
            IsUser = false,
            Text = "নতুন আলাপ শুরু হয়েছে। যা জানতে চান, লিখে পাঠান।",
            Tool = "Welcome"
        });
        await Task.CompletedTask;
    }

    public sealed class ChatMessage
    {
        public bool IsUser { get; set; }
        public string Text { get; set; } = string.Empty;
        public List<AiTable> Tables { get; set; } = new();
        public string? Note { get; set; }
        public string Tool { get; set; } = string.Empty;
        public long ElapsedMs { get; set; }
        public bool IsRefused { get; set; }
        public bool UsedProvider { get; set; }
    }
}
