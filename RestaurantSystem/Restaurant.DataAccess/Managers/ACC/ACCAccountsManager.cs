using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.ACC;
using Restaurant.DataAccess.Managers.Common;
using Restaurant.Domain;
using Restaurant.Domain.ACC;
using Restaurant.Domain.ORD;

namespace Restaurant.DataAccess.Managers.ACC;

public class ACCAccountsManager : BaseDataManager, IACCAccounts
{
    public ACCAccountsManager(IDbContextFactory<RestaurantDbConModel> contextFactory) : base(contextFactory)
    {
    }

    #region Expenses & purchases

    public IList<ACC_ExpenseListDTO> GetExpenses(ExpenseKind? kind, DateTime from, DateTime to, string? search)
    {
        try
        {
            using var db = NewContext();
            var query = db.ACC_Expenses.AsNoTracking()
                .Where(e => e.IsActive && e.ExpenseDate >= from && e.ExpenseDate < to);

            if (kind.HasValue)
                query = query.Where(e => e.Kind == kind.Value);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(e =>
                    e.Category.Contains(term) ||
                    e.ItemName.Contains(term) ||
                    (e.Vendor != null && e.Vendor.Contains(term)) ||
                    (e.Notes != null && e.Notes.Contains(term)));
            }

            var rows = query
                .OrderByDescending(e => e.ExpenseDate)
                .ThenByDescending(e => e.Id)
                .ToList();

            return rows.Select(ToDto).ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public ACC_Expense? GetExpense(int id)
    {
        try
        {
            using var db = NewContext();
            return db.ACC_Expenses.AsNoTracking().FirstOrDefault(e => e.Id == id);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public int SaveExpense(ACC_Expense entity, string userName)
    {
        try
        {
            using var db = NewContext();
            Validate(entity);

            if (entity.Id > 0)
            {
                var existing = db.ACC_Expenses.Find(entity.Id)
                               ?? throw new InvalidOperationException("Expense not found.");

                CopyEditableFields(entity, existing);
                existing.RecordedBy = userName;
                db.SaveChanges();
                return existing.Id;
            }

            entity.Id = 0;
            entity.IsActive = true;
            entity.RecordedBy = userName;
            entity.RecordedOn = DateTime.Now;
            db.ACC_Expenses.Add(entity);
            db.SaveChanges();
            return entity.Id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool DeleteExpense(int id, string userName)
    {
        try
        {
            using var db = NewContext();
            var row = db.ACC_Expenses.Find(id);
            if (row is null) return false;

            row.IsActive = false;
            row.RecordedBy = userName;
            db.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public int CopyPreviousMonthBills(DateTime month, string userName)
    {
        try
        {
            using var db = NewContext();
            var monthStart = new DateTime(month.Year, month.Month, 1);
            var monthEnd = monthStart.AddMonths(1);
            var prevStart = monthStart.AddMonths(-1);
            var prevEnd = monthStart;

            // Never copy twice into the same month — the owner can edit the copies instead.
            var already = db.ACC_Expenses.Any(e =>
                e.IsActive && e.Kind == ExpenseKind.Monthly &&
                e.ExpenseDate >= monthStart && e.ExpenseDate < monthEnd);
            if (already) return 0;

            var previous = db.ACC_Expenses.AsNoTracking()
                .Where(e => e.IsActive && e.Kind == ExpenseKind.Monthly &&
                            e.ExpenseDate >= prevStart && e.ExpenseDate < prevEnd)
                .ToList();

            if (previous.Count == 0) return 0;

            var daysInMonth = DateTime.DaysInMonth(monthStart.Year, monthStart.Month);
            foreach (var bill in previous)
            {
                db.ACC_Expenses.Add(new ACC_Expense
                {
                    Kind = ExpenseKind.Monthly,
                    ExpenseDate = new DateTime(monthStart.Year, monthStart.Month,
                        Math.Min(bill.ExpenseDate.Day, daysInMonth)),
                    Category = bill.Category,
                    ItemName = bill.ItemName,
                    Amount = bill.Amount,
                    UnitPrice = bill.UnitPrice,
                    Vendor = bill.Vendor,
                    PaymentMethod = bill.PaymentMethod,
                    Notes = bill.Notes,
                    IsActive = true,
                    RecordedBy = userName,
                    RecordedOn = DateTime.Now
                });
            }

            db.SaveChanges();
            return previous.Count;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion

    #region Suggestions

    public IList<string> GetPurchaseItemNames(int take = 200)
    {
        try
        {
            using var db = NewContext();
            return db.ACC_Expenses.AsNoTracking()
                .Where(e => e.IsActive && e.Kind == ExpenseKind.Purchase && e.ItemName != "")
                .Select(e => e.ItemName)
                .Distinct()
                .OrderBy(name => name)
                .Take(take)
                .ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public IList<string> GetVendorNames(int take = 200)
    {
        try
        {
            using var db = NewContext();
            return db.ACC_Expenses.AsNoTracking()
                .Where(e => e.IsActive && e.Vendor != null && e.Vendor != "")
                .Select(e => e.Vendor!)
                .Distinct()
                .OrderBy(name => name)
                .Take(take)
                .ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion

    #region Cash drawer

    public ACC_CashSetting GetCashSetting()
    {
        try
        {
            using var db = NewContext();
            return db.ACC_CashSettings.AsNoTracking().OrderBy(c => c.Id).FirstOrDefault()
                   ?? new ACC_CashSetting();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool SaveCashSetting(decimal openingCash, DateTime openingDate, string userName)
    {
        try
        {
            using var db = NewContext();
            var row = db.ACC_CashSettings.OrderBy(c => c.Id).FirstOrDefault();
            if (row is null)
            {
                db.ACC_CashSettings.Add(new ACC_CashSetting
                {
                    OpeningCash = openingCash,
                    OpeningDate = openingDate.Date,
                    IsActive = true,
                    RecordedBy = userName,
                    RecordedOn = DateTime.Now
                });
            }
            else
            {
                row.OpeningCash = openingCash;
                row.OpeningDate = openingDate.Date;
                row.RecordedBy = userName;
            }

            db.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion

    #region Reporting

    public ACC_SummaryDTO GetSummary(DateTime month)
    {
        try
        {
            using var db = NewContext();

            var monthStart = new DateTime(month.Year, month.Month, 1);
            var monthEnd = monthStart.AddMonths(1);
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);
            var sixMonthsFrom = monthStart.AddMonths(-5);

            var setting = db.ACC_CashSettings.AsNoTracking().OrderBy(c => c.Id).FirstOrDefault()
                          ?? new ACC_CashSetting();

            var validOrderIds = db.ORD_Orders.AsNoTracking()
                .Where(o => o.IsActive && o.OrderStatus != OrderStatus.Cancelled)
                .Select(o => o.Id);

            // ── Selected month (plus the five months before it for the mini trend) ──
            var orders = db.ORD_Orders.AsNoTracking()
                .Where(o => o.IsActive &&
                            o.OrderStatus != OrderStatus.Cancelled &&
                            o.RecordedOn >= sixMonthsFrom && o.RecordedOn < monthEnd)
                .Select(o => new { o.RecordedOn, o.TotalAmount })
                .ToList();

            var expenses = db.ACC_Expenses.AsNoTracking()
                .Where(e => e.IsActive &&
                            e.ExpenseDate >= sixMonthsFrom && e.ExpenseDate < monthEnd)
                .Select(e => new { e.ExpenseDate, e.Kind, e.Category, e.Amount })
                .ToList();

            var monthOrders = orders
                .Where(o => o.RecordedOn >= monthStart && o.RecordedOn < monthEnd)
                .ToList();
            var monthExpenses = expenses
                .Where(e => e.ExpenseDate >= monthStart && e.ExpenseDate < monthEnd)
                .ToList();

            var collected = db.PAY_Payments.AsNoTracking()
                .Where(p => p.IsActive && p.Status == "Completed" &&
                            validOrderIds.Contains(p.OrderId) &&
                            p.PaidAt >= monthStart && p.PaidAt < monthEnd)
                .Sum(p => (decimal?)p.Amount) ?? 0m;

            var todaySales = db.ORD_Orders.AsNoTracking()
                .Where(o => o.IsActive && o.OrderStatus != OrderStatus.Cancelled &&
                            o.RecordedOn >= today && o.RecordedOn < tomorrow)
                .Sum(o => (decimal?)o.TotalAmount) ?? 0m;

            var todayExpenses = db.ACC_Expenses.AsNoTracking()
                .Where(e => e.IsActive && e.ExpenseDate >= today && e.ExpenseDate < tomorrow)
                .Sum(e => (decimal?)e.Amount) ?? 0m;

            var cashInAll = db.PAY_Payments.AsNoTracking()
                .Where(p => p.IsActive && p.Status == "Completed" &&
                            p.PaymentMethod == PaymentMethod.Cash &&
                            validOrderIds.Contains(p.OrderId) &&
                            p.PaidAt >= setting.OpeningDate)
                .Sum(p => (decimal?)p.Amount) ?? 0m;

            var cashOutAll = db.ACC_Expenses.AsNoTracking()
                .Where(e => e.IsActive && e.PaymentMethod == PaymentMethod.Cash &&
                            e.ExpenseDate >= setting.OpeningDate)
                .Sum(e => (decimal?)e.Amount) ?? 0m;

            var cashInToday = db.PAY_Payments.AsNoTracking()
                .Where(p => p.IsActive && p.Status == "Completed" &&
                            p.PaymentMethod == PaymentMethod.Cash &&
                            validOrderIds.Contains(p.OrderId) &&
                            p.PaidAt >= today && p.PaidAt < tomorrow)
                .Sum(p => (decimal?)p.Amount) ?? 0m;

            var cashOutToday = db.ACC_Expenses.AsNoTracking()
                .Where(e => e.IsActive && e.PaymentMethod == PaymentMethod.Cash &&
                            e.ExpenseDate >= today && e.ExpenseDate < tomorrow)
                .Sum(e => (decimal?)e.Amount) ?? 0m;

            var recentRows = db.ACC_Expenses.AsNoTracking()
                .Where(e => e.IsActive)
                .OrderByDescending(e => e.ExpenseDate)
                .ThenByDescending(e => e.Id)
                .Take(10)
                .ToList();

            var monthlyBillCount = db.ACC_Expenses.Count(e =>
                e.IsActive && e.Kind == ExpenseKind.Monthly &&
                e.ExpenseDate >= monthStart && e.ExpenseDate < monthEnd);

            var prevStart = monthStart.AddMonths(-1);
            var previousMonthlyBillCount = db.ACC_Expenses.Count(e =>
                e.IsActive && e.Kind == ExpenseKind.Monthly &&
                e.ExpenseDate >= prevStart && e.ExpenseDate < monthStart);

            // ── Category mix ──
            var categories = monthExpenses
                .GroupBy(e => e.Category)
                .Select(g => new ACC_CategoryTotalDTO
                {
                    Category = g.Key,
                    Amount = g.Sum(x => x.Amount)
                })
                .OrderByDescending(c => c.Amount)
                .ToList();

            var categoryTotal = categories.Sum(c => c.Amount);
            foreach (var category in categories)
                category.Share = categoryTotal > 0m ? category.Amount / categoryTotal * 100m : 0m;

            // ── Daily rhythm for the selected month ──
            var daysInMonth = DateTime.DaysInMonth(monthStart.Year, monthStart.Month);
            var lastVisibleDay = monthStart.Year == today.Year && monthStart.Month == today.Month
                ? Math.Min(today.Day, daysInMonth)
                : daysInMonth;

            var salesByDay = monthOrders
                .GroupBy(o => o.RecordedOn.Date)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.TotalAmount));
            var expensesByDay = monthExpenses
                .GroupBy(e => e.ExpenseDate.Date)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));

            var trend = new List<ACC_DailyTotalDTO>();
            for (var day = 1; day <= lastVisibleDay; day++)
            {
                var date = monthStart.AddDays(day - 1);
                trend.Add(new ACC_DailyTotalDTO
                {
                    Day = date,
                    Sales = salesByDay.GetValueOrDefault(date),
                    Expenses = expensesByDay.GetValueOrDefault(date)
                });
            }

            // ── Six-month comparison ──
            var months = new List<ACC_MonthTotalDTO>();
            for (var i = 5; i >= 0; i--)
            {
                var start = monthStart.AddMonths(-i);
                var end = start.AddMonths(1);
                months.Add(new ACC_MonthTotalDTO
                {
                    MonthStart = start,
                    Sales = orders.Where(o => o.RecordedOn >= start && o.RecordedOn < end)
                                  .Sum(o => o.TotalAmount),
                    Expenses = expenses.Where(e => e.ExpenseDate >= start && e.ExpenseDate < end)
                                       .Sum(e => e.Amount)
                });
            }

            return new ACC_SummaryDTO
            {
                MonthStart = monthStart,
                MonthEnd = monthEnd,
                Sales = monthOrders.Sum(o => o.TotalAmount),
                Collected = collected,
                Expenses = monthExpenses.Sum(e => e.Amount),
                Purchases = monthExpenses.Where(e => e.Kind == ExpenseKind.Purchase).Sum(e => e.Amount),
                DailyExpenses = monthExpenses.Where(e => e.Kind == ExpenseKind.Daily).Sum(e => e.Amount),
                MonthlyExpenses = monthExpenses.Where(e => e.Kind == ExpenseKind.Monthly).Sum(e => e.Amount),
                TodaySales = todaySales,
                TodayExpenses = todayExpenses,
                OpeningCash = setting.OpeningCash,
                OpeningDate = setting.OpeningDate,
                CashInAllTime = cashInAll,
                CashOutAllTime = cashOutAll,
                CashInToday = cashInToday,
                CashOutToday = cashOutToday,
                Categories = categories,
                Trend = trend,
                Months = months,
                Recent = recentRows.Select(ToDto).ToList(),
                MonthlyBillCount = monthlyBillCount,
                PreviousMonthlyBillCount = previousMonthlyBillCount
            };
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion

    private static void Validate(ACC_Expense entity)
    {
        if (!Enum.IsDefined(typeof(ExpenseKind), entity.Kind))
            throw new InvalidOperationException("Choose a valid expense type.");

        if (entity.ExpenseDate == default)
            throw new InvalidOperationException("Choose the expense date.");

        if (string.IsNullOrWhiteSpace(entity.Category))
            throw new InvalidOperationException("Choose or type a category.");

        if (string.IsNullOrWhiteSpace(entity.ItemName))
            throw new InvalidOperationException("Enter what was bought or paid for.");

        if (entity.Amount <= 0m)
            throw new InvalidOperationException("Amount must be greater than zero.");

        if (entity.Quantity.HasValue && entity.Quantity.Value <= 0m)
            throw new InvalidOperationException("Quantity must be greater than zero.");

        if (entity.UnitPrice < 0m)
            throw new InvalidOperationException("Unit price cannot be negative.");
    }

    private static void CopyEditableFields(ACC_Expense source, ACC_Expense target)
    {
        target.Kind = source.Kind;
        target.ExpenseDate = source.ExpenseDate;
        target.Category = source.Category.Trim();
        target.ItemName = source.ItemName.Trim();
        target.Quantity = source.Quantity;
        target.Unit = string.IsNullOrWhiteSpace(source.Unit) ? null : source.Unit.Trim();
        target.UnitPrice = source.UnitPrice;
        target.Amount = source.Amount;
        target.Vendor = string.IsNullOrWhiteSpace(source.Vendor) ? null : source.Vendor.Trim();
        target.PaymentMethod = source.PaymentMethod;
        target.Notes = string.IsNullOrWhiteSpace(source.Notes) ? null : source.Notes.Trim();
        target.IsActive = true;
    }

    private static ACC_ExpenseListDTO ToDto(ACC_Expense e) => new()
    {
        Id = e.Id,
        Kind = e.Kind,
        ExpenseDate = e.ExpenseDate,
        Category = e.Category,
        ItemName = e.ItemName,
        Quantity = e.Quantity,
        Unit = e.Unit,
        UnitPrice = e.UnitPrice,
        Amount = e.Amount,
        Vendor = e.Vendor,
        PaymentMethod = e.PaymentMethod,
        Notes = e.Notes
    };
}
