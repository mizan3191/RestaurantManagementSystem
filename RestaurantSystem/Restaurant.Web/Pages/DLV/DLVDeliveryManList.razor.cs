using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.DLV;
using Restaurant.Domain.DLV;

namespace Restaurant.Web.Pages.DLV;

public partial class DLVDeliveryManList(IDLVDelivery delivery, IDbLogger logger) : SecurityPage
{
    private readonly IDLVDelivery m_Delivery = delivery;
    private readonly IDbLogger m_Log = logger;

    public IList<DLV_DeliveryManListDTO> DeliveryMen { get; set; } = new List<DLV_DeliveryManListDTO>();
    public string NewUserId { get; set; } = string.Empty;
    public string NewVehicle { get; set; } = string.Empty;

    protected override async Task OnInitializedAsync()
    {
        try { await LoadAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }

    private async Task LoadAsync() => DeliveryMen = await Task.Run(() => m_Delivery.GetAllDeliveryMen());

    private async Task CreateAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(NewUserId)) return;
            var user = await CurrentUserNameAsync();
            await Task.Run(() => m_Delivery.CreateDeliveryMan(new DLV_DeliveryMan
            {
                UserId = NewUserId,
                VehicleType = NewVehicle,
                IsAvailable = true,
                IsActive = true,
                RecordedBy = user,
                RecordedOn = DateTime.Now
            }));
            NewUserId = string.Empty;
            NewVehicle = string.Empty;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }

    private async Task ToggleAsync(int id)
    {
        try
        {
            var entity = await Task.Run(() => m_Delivery.GetDeliveryMan(id));
            if (entity is null) return;
            await Task.Run(() => m_Delivery.UpdateAvailability(id, !entity.IsAvailable));
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString());
            throw;
        }
    }
}
