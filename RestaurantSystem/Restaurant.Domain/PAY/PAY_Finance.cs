using Restaurant.Domain;

namespace Restaurant.Domain.PAY;

public class PAY_Payment : IRecordedEntity
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public string? TransactionId { get; set; }
    public string Status { get; set; } = "Completed";
    public DateTime? PaidAt { get; set; }
    public string? PaidBy { get; set; }

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }
}

public class PAY_Discount : IRecordedEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public DiscountType DiscountType { get; set; }
    public decimal Value { get; set; }
    public DiscountScope Scope { get; set; }
    public decimal MinPurchaseAmount { get; set; }
    public decimal MaxDiscountAmount { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime ValidTo { get; set; }
    public string? ApplicableRole { get; set; }
    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }
}

public class PAY_PaymentListDTO
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public string? TransactionId { get; set; }
    public DateTime? PaidAt { get; set; }
}

public class PAY_DiscountListDTO
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string DiscountType { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public string Scope { get; set; } = string.Empty;
    public string? ApplicableRole { get; set; }
    public bool IsActive { get; set; }
}
