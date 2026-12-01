using Microsoft.AspNetCore.Components;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.DLV;
using Restaurant.Domain.DLV;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.DLV;

public partial class DLVDeliveryBoard(IDLVDelivery delivery, IDbLogger logger) : SecurityPage
{
    private readonly IDLVDelivery m_Delivery = delivery;
    private readonly IDbLogger m_Log = logger;

    public IList<DLV_DeliveryManListDTO> DeliveryMen { get; set; } = new List<DLV_DeliveryManListDTO>();
    public IList<ORD_OrderListDTO> AssignedOrders { get; set; } = new List<ORD_OrderListDTO>();

    protected override async Task OnInitializedAsync()
    {
        try { DeliveryMen = await Task.Run(() => m_Delivery.GetAllDeliveryMen()); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task OnManChangedAsync(ChangeEventArgs args)
    {
        try
        {
            int.TryParse(args.Value?.ToString(), out var id);
            AssignedOrders = id > 0 ? await Task.Run(() => m_Delivery.GetAssignedOrders(id)) : new List<ORD_OrderListDTO>();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }
}
