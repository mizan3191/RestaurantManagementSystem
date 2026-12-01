using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.PAY;
using Restaurant.Domain.PAY;

namespace Restaurant.Web.Pages.PAY;

public partial class PAYDiscountList(IPAYFinance finance, IDbLogger logger) : SecurityPage
{
    private readonly IPAYFinance m_Finance = finance;
    private readonly IDbLogger m_Log = logger;

    public IList<PAY_DiscountListDTO> DiscountList { get; set; } = new List<PAY_DiscountListDTO>();
    public string ErrorMessage { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try { await LoadAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load discounts. Please try again.";
        }
    }

    private async Task LoadAsync() =>
        DiscountList = await Task.Run(() => m_Finance.GetAllDiscounts());

    private async Task ToggleActiveAsync(PAY_DiscountListDTO discount)
    {
        try
        {
            var entity = await Task.Run(() => m_Finance.GetDiscount(discount.Id));
            if (entity is null) return;

            entity.IsActive = !entity.IsActive;
            entity.RecordedBy = await CurrentUserNameAsync();
            await Task.Run(() => m_Finance.UpdateDiscount(entity));
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not update the discount. Please try again.";
        }
    }
}
