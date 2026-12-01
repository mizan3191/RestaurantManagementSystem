using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.PAY;
using Restaurant.Domain;
using Restaurant.Domain.PAY;

namespace Restaurant.Web.Pages.PAY;

public partial class PAYDiscountEdit(
    IPAYFinance finance,
    IDbLogger logger,
    NavigationManager navigation) : SecurityPage
{
    private readonly IPAYFinance m_Finance = finance;
    private readonly IDbLogger m_Log = logger;
    private readonly NavigationManager m_Navigation = navigation;

    [SupplyParameterFromQuery(Name = "id")]
    public int Id { get; set; }

    public PAY_Discount Model { get; set; } = new();
    public IReadOnlyList<string> Roles { get; } = AppConstants.Roles;
    public bool IsEdit => Id > 0;
    public bool IsSaving { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            if (IsEdit)
            {
                var existing = await Task.Run(() => m_Finance.GetDiscount(Id));
                if (existing is not null) Model = existing;
                else ErrorMessage = "Discount not found.";
            }
            else
            {
                Model = new PAY_Discount
                {
                    DiscountType = DiscountType.Percentage,
                    Value = 10m,
                    Scope = DiscountScope.Order,
                    ValidFrom = DateTime.Today,
                    ValidTo = DateTime.Today.AddYears(1),
                    IsActive = true,
                    RecordedBy = await CurrentUserNameAsync(),
                    RecordedOn = DateTime.Now
                };
            }
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load the discount. Please try again.";
        }
    }

    private async Task SaveAsync()
    {
        try
        {
            IsSaving = true;
            ErrorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(Model.Name) || Model.Value <= 0)
            {
                ErrorMessage = "Name and a value greater than zero are required.";
                return;
            }

            if (Model.ValidTo < Model.ValidFrom)
            {
                ErrorMessage = "Valid To must be after Valid From.";
                return;
            }

            Model.RecordedBy = await CurrentUserNameAsync();

            if (IsEdit) await Task.Run(() => m_Finance.UpdateDiscount(Model));
            else await Task.Run(() => m_Finance.CreateDiscount(Model));

            m_Navigation.NavigateTo(Navigator.DiscountList);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not save the discount. Please try again.";
        }
        finally { IsSaving = false; }
    }
}
