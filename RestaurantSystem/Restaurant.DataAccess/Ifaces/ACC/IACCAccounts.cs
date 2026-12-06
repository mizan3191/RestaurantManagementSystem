using Restaurant.Domain.ACC;

namespace Restaurant.DataAccess.Ifaces.ACC;

public interface IACCAccounts
{
    #region Expenses & purchases
    IList<ACC_ExpenseListDTO> GetExpenses(ExpenseKind? kind, DateTime from, DateTime to, string? search);
    ACC_Expense? GetExpense(int id);
    int SaveExpense(ACC_Expense entity, string userName);
    bool DeleteExpense(int id, string userName);
    int CopyPreviousMonthBills(DateTime month, string userName);
    IList<string> GetPurchaseItemNames(int take = 200);
    IList<string> GetVendorNames(int take = 200);
    #endregion

    #region Cash drawer
    ACC_CashSetting GetCashSetting();
    bool SaveCashSetting(decimal openingCash, DateTime openingDate, string userName);
    #endregion

    #region Reporting
    ACC_SummaryDTO GetSummary(DateTime month);
    #endregion
}
