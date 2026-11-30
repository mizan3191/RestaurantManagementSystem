using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.CUS;
using Restaurant.Domain.CUS;
using Restaurant.Domain.DLV;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.CUS;

public partial class CUSTrackOrder(ICUSCustomer customers, IDbLogger logger) : LivePageBase
{
    private readonly ICUSCustomer m_Customers = customers;
    private readonly IDbLogger m_Log = logger;

    [SupplyParameterFromQuery(Name = "id")]
    public int Id { get; set; }

    public ORD_Order? Order { get; set; }
    public DLV_DeliveryManListDTO? DeliveryMan { get; set; }

    protected override async Task OnInitializedAsync()
    {
        try { await RefreshAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }

    protected override async Task RefreshAsync()
    {
        try
        {
            var userId = await CurrentUserIdAsync();
            Order = await Task.Run(() => m_Customers.GetMyOrder(Id, userId));
            DeliveryMan = Order is null ? null : await Task.Run(() => m_Customers.GetAssignedDeliveryMan(Id));
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }
}
