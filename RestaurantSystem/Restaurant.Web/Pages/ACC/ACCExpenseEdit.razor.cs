using Restaurant.Common;
using Microsoft.AspNetCore.Components;
using Restaurant.DataAccess.Ifaces.ACC;
using Restaurant.Domain;
using Restaurant.Domain.ACC;

namespace Restaurant.Web.Pages.ACC;

public partial class ACCExpenseEdit(
    IACCAccounts accounts,
    IDbLogger logger,
    NavigationManager navigation) : SecurityPage
{
    private readonly IACCAccounts m_Accounts = accounts;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;

    [SupplyParameterFromQuery(Name = "id")]
    public int Id { get; set; }

    [SupplyParameterFromQuery(Name = "kind")]
    public string? Kind { get; set; }

    public ACC_Expense Model { get; set; } = new();
    public IList<string> ItemSuggestions { get; set; } = new List<string>();
    public IList<string> VendorSuggestions { get; set; } = new List<string>();
    public bool IsEdit => Id > 0;
    public bool IsSaving { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;

    public IReadOnlyList<string> Categories => ACC_Catalog.Categories(Model.Kind);
    public IReadOnlyList<string> Units => ACC_Catalog.Units;

    public decimal CalculatedAmount =>
        (Model.Quantity ?? 0m) > 0m && Model.UnitPrice > 0m
            ? Math.Round((Model.Quantity ?? 0m) * Model.UnitPrice, 2)
            : 0m;

    public bool CanUseCalculated => CalculatedAmount > 0m && CalculatedAmount != Model.Amount;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            if (IsEdit)
            {
                var existing = await Task.Run(() => m_Accounts.GetExpense(Id));
                if (existing is null)
                {
                    ErrorMessage = "That entry no longer exists.";
                    Model = NewModel(ParseKind(Kind));
                    return;
                }

                Model = existing;
            }
            else
            {
                Model = NewModel(ParseKind(Kind));
            }

            await LoadSuggestionsAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not open the entry. Please try again.";
        }
    }

    private async Task LoadSuggestionsAsync()
    {
        try
        {
            var items = await Task.Run(() => m_Accounts.GetPurchaseItemNames());
            var vendors = await Task.Run(() => m_Accounts.GetVendorNames());
            ItemSuggestions = items;
            VendorSuggestions = vendors;
        }
        catch (Exception ex)
        {
            // Suggestions are a convenience only — never block the form.
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
        }
    }

    private static ACC_Expense NewModel(ExpenseKind kind)
    {
        var categories = ACC_Catalog.Categories(kind);
        return new ACC_Expense
        {
            Kind = kind,
            ExpenseDate = DateTime.Today,
            Category = categories.Count > 0 ? categories[0] : "Other",
            PaymentMethod = PaymentMethod.Cash
        };
    }

    private static ExpenseKind ParseKind(string? value)
    {
        return Enum.TryParse<ExpenseKind>(value, true, out var kind) ? kind : ExpenseKind.Purchase;
    }

    private void SetKind(ExpenseKind kind)
    {
        if (Model.Kind == kind)
            return;

        Model.Kind = kind;
        if (!ACC_Catalog.Categories(kind).Contains(Model.Category, StringComparer.OrdinalIgnoreCase))
            Model.Category = ACC_Catalog.Categories(kind).FirstOrDefault() ?? "Other";
    }

    private void UseCalculated()
    {
        if (CalculatedAmount > 0m)
            Model.Amount = CalculatedAmount;
    }

    private async Task SaveAsync()
    {
        try
        {
            IsSaving = true;
            ErrorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(Model.ItemName))
            {
                ErrorMessage = "What did you buy or pay for? Enter a short name.";
                return;
            }

            if (Model.Amount <= 0m && CalculatedAmount > 0m)
                Model.Amount = CalculatedAmount;

            if (Model.Amount <= 0m)
            {
                ErrorMessage = "Enter the amount you spent.";
                return;
            }

            if (Model.ExpenseDate == default)
            {
                ErrorMessage = "Choose the date of this expense.";
                return;
            }

            var user = await CurrentUserNameAsync();
            await Task.Run(() => m_Accounts.SaveExpense(Model, user));

            m_Navigation.NavigateTo($"{Navigator.ExpenseList}?saved=1");
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = ex is InvalidOperationException
                ? ex.Message
                : "Could not save this entry. Please try again.";
        }
        finally
        {
            IsSaving = false;
        }
    }
}
