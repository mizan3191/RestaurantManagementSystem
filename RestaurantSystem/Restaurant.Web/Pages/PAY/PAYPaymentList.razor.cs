using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.PAY;
using Restaurant.Domain.PAY;

namespace Restaurant.Web.Pages.PAY;

public partial class PAYPaymentList(IPAYFinance finance, IDbLogger logger) : SecurityPage
{
    private readonly IPAYFinance m_Finance = finance;
    private readonly IDbLogger m_Log = logger;

    public IList<PAY_PaymentListDTO> PaymentList { get; set; } = new List<PAY_PaymentListDTO>();
    public string? StatusMessage { get; set; }

    public decimal TotalAmount => PaymentList.Sum(p => p.Amount);

    public int CashCount => PaymentList.Count(p => IsMethod(p.PaymentMethod, "Cash"));
    public int OnlineCount => PaymentList.Count(p => IsMethod(p.PaymentMethod, "Online"));

    protected override Task OnInitializedAsync() => LoadAsync();

    public async Task LoadAsync()
    {
        try
        {
            StatusMessage = null;
            PaymentList = await Task.Run(() => m_Finance.GetAllPayments());
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            StatusMessage = "Payments could not be loaded. Please refresh the page.";
        }
    }

    private static string Normalize(string? method) => (method ?? string.Empty).Trim();

    private static bool IsMethod(string? method, string expected) =>
        string.Equals(Normalize(method), expected, StringComparison.OrdinalIgnoreCase) ||
        (expected == "Online" && Normalize(method).Equals("3", StringComparison.OrdinalIgnoreCase)) ||
        (expected == "Cash" && Normalize(method).Equals("1", StringComparison.OrdinalIgnoreCase));

    public static string MethodClass(string? method) => Normalize(method).ToLowerInvariant() switch
    {
        "cash" or "1" => "pay-method--cash",
        "card" or "2" => "pay-method--card",
        "online" or "3" => "pay-method--online",
        "split" or "4" => "pay-method--split",
        _ => "pay-method--other"
    };

    public static string MethodIcon(string? method) => Normalize(method).ToLowerInvariant() switch
    {
        "cash" or "1" => "💵",
        "card" or "2" => "💳",
        "online" or "3" => "🌐",
        "split" or "4" => "🧮",
        _ => "•"
    };

    public static string MethodLabel(string? method) => Normalize(method).ToLowerInvariant() switch
    {
        "cash" or "1" => "Cash",
        "card" or "2" => "Card",
        "online" or "3" => "Online",
        "split" or "4" => "Split",
        "" => "—",
        _ => Normalize(method)
    };
}
