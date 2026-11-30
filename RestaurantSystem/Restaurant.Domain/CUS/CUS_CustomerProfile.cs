namespace Restaurant.Domain.CUS;

/// <summary>Online customer's delivery details, keyed by Identity user id.</summary>
public class CUS_CustomerProfile : IRecordedEntity
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string? Landmark { get; set; }

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }
}

public class CUS_CustomerProfileDTO
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
}
