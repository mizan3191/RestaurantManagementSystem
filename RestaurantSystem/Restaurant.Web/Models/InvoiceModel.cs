using Restaurant.Domain.ORD;
using Restaurant.Domain.PAY;

namespace Restaurant.Web.Models;

/// <summary>Print-ready invoice view model. Totals are derived — never stored twice.</summary>
public class InvoiceModel
{
    public ORD_Order? Order { get; set; }
    public IList<PAY_PaymentListDTO> Payments { get; set; } = new List<PAY_PaymentListDTO>();

    public decimal PaidAmount => Payments.Sum(p => p.Amount);
    public decimal DueAmount => Math.Max(0m, (Order?.TotalAmount ?? 0m) - PaidAmount);
    public decimal ChangeAmount => Math.Max(0m, PaidAmount - (Order?.TotalAmount ?? 0m));

    public string PaymentStatusLabel => DueAmount <= 0m && Order is not null
        ? "PAID"
        : PaidAmount > 0m ? "PARTIAL" : "UNPAID";
}
