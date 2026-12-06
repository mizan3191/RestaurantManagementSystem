using Restaurant.Common;
using Microsoft.AspNetCore.Components;
using Restaurant.DataAccess.Ifaces.ACC;
using Restaurant.Domain.ACC;

namespace Restaurant.Web.Pages.ACC;

public partial class ACCExpenseList(IACCAccounts accounts, IDbLogger logger) : SecurityPage
{
    private readonly IACCAccounts m_Accounts = accounts;
    private readonly IDbLogger m_Log = logger;

    [SupplyParameterFromQuery(Name = "saved")]
    public int Saved { get; set; }

    public IList<ACC_ExpenseListDTO> Rows { get; set; } = new List<ACC_ExpenseListDTO>();
    public ExpenseKind? KindFilter { get; set; }
    public DateTime From { get; set; } = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    public DateTime To { get; set; } = DateTime.Today;
    public string Search { get; set; } = string.Empty;

    public bool IsLoading { get; set; }
    public bool IsBusy { get; set; }
    public string? Toast { get; set; }
    public string? ErrorMessage { get; set; }

    public int PendingDeleteId { get; set; }

    public decimal Total => Rows.Sum(r => r.Amount);
    public decimal PurchaseTotal => Rows.Where(r => r.Kind == ExpenseKind.Purchase).Sum(r => r.Amount);
    public decimal DailyTotal => Rows.Where(r => r.Kind == ExpenseKind.Daily).Sum(r => r.Amount);
    public decimal MonthlyTotal => Rows.Where(r => r.Kind == ExpenseKind.Monthly).Sum(r => r.Amount);
    public string RangeLabel => $"{From:dd MMM yyyy} â€” {To:dd MMM yyyy}";

    protected override async Task OnInitializedAsync()
    {
        if (Saved == 1)
            Toast = "Entry saved. Your cash and profit figures are updated.";

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            IsLoading = true;
            ErrorMessage = null;
            var kind = KindFilter;
            var from = From.Date;
            var to = To.Date.AddDays(1);
            var search = Search?.Trim();

            if (to <= from)
            {
                ErrorMessage = "The To date must be after the From date.";
                Rows = new List<ACC_ExpenseListDTO>();
                return;
            }

            Rows = await Task.Run(() => m_Accounts.GetExpenses(kind, from, to, search));
            PendingDeleteId = 0;
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load the entries. Please try again.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task SetKindAsync(ExpenseKind? kind)
    {
        KindFilter = kind;
        Toast = null;
        await LoadAsync();
    }

    private async Task ResetAsync()
    {
        KindFilter = null;
        From = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        To = DateTime.Today;
        Search = string.Empty;
        Toast = null;
        await LoadAsync();
    }

    private void AskDelete(int id)
    {
        PendingDeleteId = id;
        ErrorMessage = null;
    }

    private void CancelDelete()
    {
        PendingDeleteId = 0;
    }

    private async Task ConfirmDeleteAsync(int id)
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            var user = await CurrentUserNameAsync();
            var removed = await Task.Run(() => m_Accounts.DeleteExpense(id, user));
            Toast = removed ? "Entry removed. Totals are updated." : "That entry was already removed.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not remove the entry.";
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
