using Restaurant.Domain;
using Restaurant.Domain.PAY;

namespace Restaurant.DataAccess.Ifaces.PAY;

public interface IPAYFinance
{
    #region Payment
    IList<PAY_PaymentListDTO> GetAllPayments();
    bool RecordPayment(int orderId, decimal amount, PaymentMethod method, string? transactionId, string userName);
    #endregion Payment

    #region Discount
    IList<PAY_DiscountListDTO> GetAllDiscounts();
    PAY_Discount? GetDiscount(int discountId);
    int CreateDiscount(PAY_Discount entity);
    bool UpdateDiscount(PAY_Discount entity);
    decimal CalculateDiscount(int discountId, decimal subTotal, string roleName, string userName);
    #endregion Discount
}
