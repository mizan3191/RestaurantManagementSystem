using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.DLV;
using Restaurant.Domain.DLV;

namespace Restaurant.Web.Pages.DLV;

public partial class DLVDeliveryManList(IDLVDelivery delivery, IDbLogger logger) : SecurityPage
{
    private readonly IDLVDelivery m_Delivery = delivery;
    private readonly IDbLogger m_Log = logger;

    public IList<DLV_DeliveryManListDTO> DeliveryMen { get; set; } = new List<DLV_DeliveryManListDTO>();
    public string ErrorMessage { get; set; } = string.Empty;
    public string SuccessMessage { get; set; } = string.Empty;
    public string Filter { get; set; } = "all";
    public string SearchText { get; set; } = string.Empty;
    public bool IsBusy { get; set; }
    public int BusyId { get; set; }

    public int TotalCount => DeliveryMen.Count;
    public int AvailableCount => DeliveryMen.Count(r => r.IsAvailable);
    public int OnDeliveryCount => DeliveryMen.Count(r => r.ActiveOrderCount > 0);
    public int OffDutyCount => DeliveryMen.Count(r => !r.IsAvailable);

    public IReadOnlyList<DLV_DeliveryManListDTO> FilteredDeliveryMen
    {
        get
        {
            IEnumerable<DLV_DeliveryManListDTO> query = Filter switch
            {
                "available" => DeliveryMen.Where(r => r.IsAvailable),
                "busy" => DeliveryMen.Where(r => r.ActiveOrderCount > 0),
                "off" => DeliveryMen.Where(r => !r.IsAvailable),
                _ => DeliveryMen
            };

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var term = SearchText.Trim();
                query = query.Where(r =>
                    r.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    r.UserId.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    r.VehicleType.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            return query.ToList();
        }
    }

    public void ShowAll() => Filter = "all";
    public void ShowAvailable() => Filter = "available";
    public void ShowOnDelivery() => Filter = "busy";
    public void ShowOffDuty() => Filter = "off";

    protected override async Task OnInitializedAsync()
    {
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        try
        {
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not load delivery men. Please try again.";
        }
    }

    private async Task LoadAsync() =>
        DeliveryMen = await Task.Run(() => m_Delivery.GetDeliveryMenWithLoad());

    private async Task ToggleAsync(int id)
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            BusyId = id;
            ErrorMessage = string.Empty;
            SuccessMessage = string.Empty;

            var entity = await Task.Run(() => m_Delivery.GetDeliveryMan(id));
            if (entity is null) return;

            var goingAvailable = !entity.IsAvailable;
            await Task.Run(() => m_Delivery.UpdateAvailability(id, goingAvailable));
            await LoadAsync();

            var rider = DeliveryMen.FirstOrDefault(r => r.Id == id);
            SuccessMessage = $"{DisplayName(rider)} is now {(goingAvailable ? "available" : "off duty")}.";
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            ErrorMessage = "Could not update the delivery man. Please try again.";
        }
        finally
        {
            IsBusy = false;
            BusyId = 0;
        }
    }

    public static string DisplayName(DLV_DeliveryManListDTO? rider) =>
        rider is null || string.IsNullOrWhiteSpace(rider.DisplayName) ? "Unnamed rider" : rider.DisplayName;

    public static string Initials(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "?";

        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";

        var compact = name.Trim();
        return compact.Length >= 2
            ? compact[..2].ToUpperInvariant()
            : compact.ToUpperInvariant();
    }

    public static string AvatarClass(string key)
    {
        var sum = key.Sum(c => (int)c);
        return $"adm-avatar--c{Math.Abs(sum) % 5 + 1}";
    }

    public static string VehicleIcon(string? vehicle)
    {
        var text = (vehicle ?? string.Empty).ToLowerInvariant();
        if (text.Contains("bike") || text.Contains("motor")) return "🏍️";
        if (text.Contains("bicycle") || text.Contains("cycle")) return "🚲";
        if (text.Contains("car") || text.Contains("van")) return "🚗";
        return "🛵";
    }

    public static bool HasLocation(DLV_DeliveryManListDTO rider) =>
        rider.CurrentLat.HasValue && rider.CurrentLng.HasValue;

    public static string LocationLabel(DLV_DeliveryManListDTO rider) =>
        rider.CurrentLat.HasValue && rider.CurrentLng.HasValue
            ? $"{rider.CurrentLat.Value:F4}, {rider.CurrentLng.Value:F4}"
            : "—";
}
