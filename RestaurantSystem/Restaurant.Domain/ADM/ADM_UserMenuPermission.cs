namespace Restaurant.Domain.ADM;

/// <summary>
/// Per-user side-menu access override. A row wins over role defaults;
/// absence of a row means the user keeps the default access for their roles.
/// </summary>
public class ADM_UserMenuPermission : IRecordedEntity
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string MenuKey { get; set; } = string.Empty;
    public bool IsAllowed { get; set; }

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }
}
