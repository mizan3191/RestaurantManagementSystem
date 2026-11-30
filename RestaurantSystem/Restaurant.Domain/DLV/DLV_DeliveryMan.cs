namespace Restaurant.Domain.DLV;

public class DLV_DeliveryMan : IRecordedEntity
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string VehicleType { get; set; } = string.Empty;
    public bool IsAvailable { get; set; } = true;
    public decimal? CurrentLat { get; set; }
    public decimal? CurrentLng { get; set; }

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }
}

public class DLV_DeliveryManListDTO
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string VehicleType { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
    public decimal? CurrentLat { get; set; }
    public decimal? CurrentLng { get; set; }
}
