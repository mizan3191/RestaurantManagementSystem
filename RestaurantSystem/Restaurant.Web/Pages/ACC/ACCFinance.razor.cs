using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.ACC;
using Restaurant.Domain.ACC;

namespace Restaurant.Web.Pages.ACC;

public partial class ACCFinance(IACCAccounts accounts, IDbLogger logger) : SecurityPage
{
    private readonly IACCAccounts m_Accounts = accounts;
    private readonly IDbLogger m_Log = logger;

    public ACC_SummaryDTO Summary { get; set; } = new();
    public DateTime SelectedMonth { get; set; } = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    public bool IsLoading { get; set; }
    public bool IsBusy { get; set; }
    public string? Toast { get; set; }
    public string? ErrorMessage { get; set; }

    public decimal OpeningCashInput { get; set; }
    public DateTime OpeningDateInput { get; set; } = DateTime.Today;

    public string MonthLabel => SelectedMonth.ToString("MMMM yyyy");
    public string MonthShort => SelectedMonth.ToString("MMM");
    public bool IsCurrentMonth => SelectedMonth.Year == DateTime.Today.Year && SelectedMonth.Month == DateTime.Today.Month;
    public string ProfitClass => Summary.Profit >= 0m ? "is-up" : "is-down";
    public decimal TrendMax => Math.Max(1m, Summary.Trend
        .SelectMany(t => new[] { t.Sales, t.Expenses })
        .DefaultIfEmpty(1m)
        .Max());
    public decimal MonthBarMax => Math.Max(1m, Summary.Months
        .SelectMany(m => new[] { m.Sales, m.Expenses })
        .DefaultIfEmpty(1m)
        .Max());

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
            Summary = await Task.Run(() => m_Accounts.GetSummary(month));
            OpeningCashInput = Summary.OpeningCash;
            OpeningDateInput = Summary.OpeningDate;
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load the money summary. Please refresh the page.";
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

    private async Task CurrentMonthAsync()
    {
        SelectedMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        Toast = null;
        await LoadAsync();
    }

    private async Task SaveOpeningCashAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;

            if (OpeningCashInput < 0m)
            {
                ErrorMessage = "Opening cash cannot be negative.";
                return;
            }

            var user = await CurrentUserNameAsync();
            await Task.Run(() => m_Accounts.SaveCashSetting(OpeningCashInput, OpeningDateInput, user));
            Toast = "Opening cash saved. Cash in hand is updated.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not save the opening cash.";
        }
        finally
        {
            IsBusy = false;
        }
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
                ? $"{copied} monthly bill{(copied == 1 ? "" : "s")} copied from the previous month. Edit the amounts after saving."
                : "Nothing was copied. Either last month has no monthly bills, or this month already has bills.";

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

    private void AddExpense(ExpenseKind kind)
    {
        Navigation.NavigateTo($"{Navigator.ExpenseEdit}?kind={kind}");
    }

    /// <summary>Currency display for this screen. The symbol lives here, not in the markup.</summary>
    private static string Money(decimal value) => Restaurant.Common.Money.Format(value);

    private static string KindBadge(ExpenseKind kind) => kind switch
    {
        ExpenseKind.Purchase => "acc-badge--purchase",
        ExpenseKind.Daily => "acc-badge--daily",
        ExpenseKind.Monthly => "acc-badge--monthly",
        _ => "acc-badge--purchase"
    };

    private static string KindIcon(ExpenseKind kind) => ACC_Catalog.KindIcon(kind);

    private static string BarHeight(decimal value, decimal max)
    {
        var percent = max <= 0m ? 0m : value / max * 100m;
        return Math.Max(percent <= 0m ? 0m : 4m, Math.Min(100m, percent)).ToString("0.#");
    }
}
