using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.PAY;
using Restaurant.Domain;
using Restaurant.Domain.PAY;

namespace Restaurant.Web.Pages.PAY;

public partial class PAYDiscountList(IPAYFinance finance, IDbLogger logger) : SecurityPage
{
    private readonly IPAYFinance m_Finance = finance;
    private readonly IDbLogger m_Log = logger;

    public IList<PAY_DiscountListDTO> DiscountList { get; set; } = new List<PAY_DiscountListDTO>();
    public string NewName { get; set; } = string.Empty;
    public DiscountType NewType { get; set; } = DiscountType.Percentage;
    public decimal NewValue { get; set; } = 10m;
    public DiscountScope NewScope { get; set; } = DiscountScope.Order;
    public string? NewRole { get; set; }

    protected override async Task OnInitializedAsync()
    {
        try { await LoadAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }

    private async Task LoadAsync() => DiscountList = await Task.Run(() => m_Finance.GetAllDiscounts());

    private async Task CreateAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(NewName)) return;
            var user = await CurrentUserNameAsync();
            await Task.Run(() => m_Finance.CreateDiscount(new PAY_Discount
            {
                Name = NewName,
                DiscountType = NewType,
                Value = NewValue,
                Scope = NewScope,
                ApplicableRole = NewRole,
                ValidFrom = DateTime.Now,
                ValidTo = DateTime.Now.AddYears(1),
                IsActive = true,
                RecordedBy = user,
                RecordedOn = DateTime.Now
            }));
            NewName = string.Empty;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }
}
