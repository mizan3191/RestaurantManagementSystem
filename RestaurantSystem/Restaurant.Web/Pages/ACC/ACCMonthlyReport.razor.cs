using Restaurant.Common;
using Microsoft.JSInterop;
using Restaurant.DataAccess.Ifaces.ACC;
using Restaurant.Domain.ACC;

namespace Restaurant.Web.Pages.ACC;

public partial class ACCMonthlyReport(
    IACCAccounts accounts,
    IDbLogger logger,
    IJSRuntime js) : SecurityPage
{
    private readonly IACCAccounts m_Accounts = accounts;
    private readonly IDbLogger m_Log = logger;
    private readonly IJSRuntime m_Js = js;

    public ACC_SummaryDTO Summary { get; set; } = new();
    public IList<ACC_ExpenseListDTO> Rows { get; set; } = new List<ACC_ExpenseListDTO>();
    public DateTime SelectedMonth { get; set; } = new(DateTime.Today.Year, DateTime.Today.Month, 1);

    public bool IsLoading { get; set; }
    public bool IsBusy { get; set; }
    public string? Toast { get; set; }
    public string? ErrorMessage { get; set; }

    public string MonthLabel => SelectedMonth.ToString("MMMM yyyy");
    public string ProfitClass => Summary.Profit >= 0m ? "is-up" : "is-down";
    public decimal Purchases => Rows.Where(r => r.Kind == ExpenseKind.Purchase).Sum(r => r.Amount);
    public decimal Daily => Rows.Where(r => r.Kind == ExpenseKind.Daily).Sum(r => r.Amount);
    public decimal Monthly => Rows.Where(r => r.Kind == ExpenseKind.Monthly).Sum(r => r.Amount);
    public decimal Total => Rows.Sum(r => r.Amount);

    protected override async Task OnInitializedAsync()
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            IsLoading = true;
            ErrorMessage = null;

            var month = SelectedMonth;
            var start = month;
            var end = month.AddMonths(1);

            Summary = await Task.Run(() => m_Accounts.GetSummary(month));
            Rows = await Task.Run(() => m_Accounts.GetExpenses(null, start, end, null));
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not build the monthly report. Please try again.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task PreviousMonthAsync()
    {
        SelectedMonth = SelectedMonth.AddMonths(-1);
        Toast = null;
        await LoadAsync();
    }

    private async Task NextMonthAsync()
    {
        SelectedMonth = SelectedMonth.AddMonths(1);
        Toast = null;
        await LoadAsync();
    }

    private async Task PrintAsync()
    {
        await m_Js.InvokeVoidAsync("print");
    }

    private async Task CopyBillsAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;

            var month = SelectedMonth;
            var user = await CurrentUserNameAsync();
            var copied = await Task.Run(() => m_Accounts.CopyPreviousMonthBills(month, user));

            Toast = copied > 0
                ? $"{copied} monthly bill{(copied == 1 ? "" : "s")} copied. Edit the amounts in Purchases & Expenses."
                : "Nothing was copied. Last month may have no monthly bills, or this month already has them.";

            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not copy last month's bills.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Edit(int id)
    {
        Navigation.NavigateTo($"{Navigator.ExpenseEdit}?id={id}");
    }

    private static string Money(decimal value) => value.ToString("N2");

    private static string KindBadge(ExpenseKind kind) => kind switch
    {
        ExpenseKind.Purchase => "acc-badge--purchase",
        ExpenseKind.Daily => "acc-badge--daily",
        ExpenseKind.Monthly => "acc-badge--monthly",
        _ => "acc-badge--purchase"
    };

    private static string KindIcon(ExpenseKind kind) => ACC_Catalog.KindIcon(kind);
}
