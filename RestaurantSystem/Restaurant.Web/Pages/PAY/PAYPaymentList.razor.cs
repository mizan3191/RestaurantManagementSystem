using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.PAY;
using Restaurant.Domain.PAY;

namespace Restaurant.Web.Pages.PAY;

public partial class PAYPaymentList(IPAYFinance finance, IDbLogger logger) : SecurityPage
{
    private readonly IPAYFinance m_Finance = finance;
    private readonly IDbLogger m_Log = logger;

    public IList<PAY_PaymentListDTO> PaymentList { get; set; } = new List<PAY_PaymentListDTO>();

    protected override async Task OnInitializedAsync()
    {
        try { PaymentList = await Task.Run(() => m_Finance.GetAllPayments()); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }
}
