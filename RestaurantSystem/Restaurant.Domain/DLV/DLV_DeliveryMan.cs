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

    /// <summary>
    /// Orders this rider is still carrying (assigned and not yet delivered). Filled in by
    /// the Delivery Board so the dispatcher can see who is already busy before assigning.
    /// </summary>
    public int ActiveOrderCount { get; set; }

    /// <summary>True when the rider is free — available and not already carrying an order.</summary>
    public bool IsIdle => IsAvailable && ActiveOrderCount == 0;

    /// <summary>Label shown in the assign dropdown, e.g. "Karim (bike · 2 active)".</summary>
    public string LoadLabel => ActiveOrderCount == 0
        ? $"{DisplayName} ({VehicleType})"
        : $"{DisplayName} ({VehicleType} · {ActiveOrderCount} active)";
}
