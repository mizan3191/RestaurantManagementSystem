namespace Restaurant.Domain.ADM;

public class ADM_ErrorLog : IRecordedEntity
{
    public int Id { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? InnerException { get; set; }
    public string? StackTrace { get; set; }
    public string? RequestPath { get; set; }
    public string? UserName { get; set; }
    public DateTime CreatedAt { get; set; }

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }
}

public class ADM_ErrorLogListDTO
{
    public int Id { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? InnerException { get; set; }
    public string? StackTrace { get; set; }
    public string? RequestPath { get; set; }
    public string? UserName { get; set; }
    public DateTime CreatedAt { get; set; }
}
