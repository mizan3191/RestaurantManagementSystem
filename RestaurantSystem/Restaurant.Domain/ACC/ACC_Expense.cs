using Restaurant.Domain;
using System.ComponentModel.DataAnnotations;

namespace Restaurant.Domain.ACC;

/// <summary>
/// Three kinds of money going out. Purchases are stock/ingredient buys
/// (chicken, beef, fruit, ice, water…); daily expenses are small everyday
/// spends; monthly expenses are recurring bills such as salary or rent.
/// </summary>
public enum ExpenseKind
{
    Purchase = 1,
    Daily = 2,
    Monthly = 3
}

/// <summary>
/// One recorded amount of money going out of the business. A purchase keeps
/// quantity/unit so the owner can see how much chicken or ice was bought,
/// while daily/monthly expenses normally leave those fields empty.
/// </summary>
public class ACC_Expense : IRecordedEntity
{
    public int Id { get; set; }
    public ExpenseKind Kind { get; set; } = ExpenseKind.Purchase;
    public DateTime ExpenseDate { get; set; } = DateTime.Today;

    public string Category { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;

    public decimal? Quantity { get; set; }
    public string? Unit { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }

    public string? Vendor { get; set; }
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;
    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; } = DateTime.Now;
}

/// <summary>
/// Single-row cash drawer starting point. Cash in hand =
/// opening cash + cash received since <see cref="OpeningDate"/> − cash spent
/// since <see cref="OpeningDate"/>.
/// </summary>
public class ACC_CashSetting : IRecordedEntity
{
    public int Id { get; set; }
    public decimal OpeningCash { get; set; }
    public DateTime OpeningDate { get; set; } = new(2020, 1, 1);
    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; } = DateTime.Now;
}

public class ACC_ExpenseListDTO
{
    public int Id { get; set; }
    public ExpenseKind Kind { get; set; }
    public string KindLabel => Kind switch
    {
        ExpenseKind.Purchase => "Purchase",
        ExpenseKind.Daily => "Daily expense",
        ExpenseKind.Monthly => "Monthly bill",
        _ => Kind.ToString()
    };
    public DateTime ExpenseDate { get; set; }
    public string Category { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal? Quantity { get; set; }
    public string? Unit { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public string? Vendor { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public string? Notes { get; set; }

    public string QuantityLabel => Quantity.HasValue
        ? $"{Quantity.Value:0.##} {Unit}".Trim()
        : "—";
}

public class ACC_CategoryTotalDTO
{
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal Share { get; set; }
}

public class ACC_DailyTotalDTO
{
    public DateTime Day { get; set; }
    public decimal Sales { get; set; }
    public decimal Expenses { get; set; }
}

public class ACC_MonthTotalDTO
{
    public DateTime MonthStart { get; set; }
    public decimal Sales { get; set; }
    public decimal Expenses { get; set; }
    public decimal Profit => Sales - Expenses;
    public string Label => MonthStart.ToString("MMM");
}

public class ACC_SummaryDTO
{
    public DateTime MonthStart { get; set; }
    public DateTime MonthEnd { get; set; }

    // Selected month
    public decimal Sales { get; set; }
    public decimal Collected { get; set; }
    public decimal Expenses { get; set; }
    public decimal Purchases { get; set; }
    public decimal DailyExpenses { get; set; }
    public decimal MonthlyExpenses { get; set; }
    public decimal Profit => Sales - Expenses;
    public decimal Margin => Sales > 0m ? Profit / Sales * 100m : 0m;

    // Today
    public decimal TodaySales { get; set; }
    public decimal TodayExpenses { get; set; }

    // Cash drawer
    public decimal OpeningCash { get; set; }
    public DateTime OpeningDate { get; set; }
    public decimal CashInAllTime { get; set; }
    public decimal CashOutAllTime { get; set; }
    public decimal CashInHand => OpeningCash + CashInAllTime - CashOutAllTime;
    public decimal CashInToday { get; set; }
    public decimal CashOutToday { get; set; }

    public IList<ACC_CategoryTotalDTO> Categories { get; set; } = new List<ACC_CategoryTotalDTO>();
    public IList<ACC_DailyTotalDTO> Trend { get; set; } = new List<ACC_DailyTotalDTO>();
    public IList<ACC_MonthTotalDTO> Months { get; set; } = new List<ACC_MonthTotalDTO>();
    public IList<ACC_ExpenseListDTO> Recent { get; set; } = new List<ACC_ExpenseListDTO>();
    public int MonthlyBillCount { get; set; }
    public int PreviousMonthlyBillCount { get; set; }
}

/// <summary>
/// Ready-made category and unit choices for the entry forms. Kept in code so
/// the owner can start recording immediately without maintaining lookup tables.
/// </summary>
public static class ACC_Catalog
{
    public static readonly string[] PurchaseCategories =
    {
        "Meat & Poultry", "Fish & Seafood", "Vegetables", "Fruits",
        "Rice & Flour", "Oil & Spices", "Dairy & Eggs", "Ice & Water",
        "Beverages", "Packaging", "Cleaning", "Other stock"
    };

    public static readonly string[] DailyCategories =
    {
        "Transport", "Gas / Fuel", "Tea & Snacks", "Repairs", "Tips",
        "Market misc", "Staff food", "Other daily"
    };

    public static readonly string[] MonthlyCategories =
    {
        "Staff salary", "Shop rent", "Electricity bill", "Internet bill",
        "Water bill", "Gas bill", "Mobile bill", "Loan / EMI",
        "Marketing", "Other monthly"
    };

    public static readonly string[] Units =
    {
        "kg", "gram", "piece", "dozen", "litre", "ml", "bag", "box", "packet", "bottle"
    };

    public static IReadOnlyList<string> Categories(ExpenseKind kind) => kind switch
    {
        ExpenseKind.Daily => DailyCategories,
        ExpenseKind.Monthly => MonthlyCategories,
        _ => PurchaseCategories
    };

    public static string KindLabel(ExpenseKind kind) => kind switch
    {
        ExpenseKind.Purchase => "Purchase",
        ExpenseKind.Daily => "Daily expense",
        ExpenseKind.Monthly => "Monthly bill",
        _ => kind.ToString()
    };

    public static string KindIcon(ExpenseKind kind) => kind switch
    {
        ExpenseKind.Purchase => "🛒",
        ExpenseKind.Daily => "☕",
        ExpenseKind.Monthly => "🧾",
        _ => "💸"
    };
}
