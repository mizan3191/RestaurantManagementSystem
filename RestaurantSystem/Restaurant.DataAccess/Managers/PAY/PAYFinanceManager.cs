using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Restaurant.Common;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.PAY;
using Restaurant.DataAccess.Managers.Common;
using Restaurant.Domain;
using Restaurant.Domain.PAY;

namespace Restaurant.DataAccess.Managers.PAY;

public class PAYFinanceManager : BaseDataManager, IPAYFinance
{
    public PAYFinanceManager(IDbContextFactory<RestaurantDbConModel> contextFactory) : base(contextFactory)
    {
    }

    #region Payment

    public IList<PAY_PaymentListDTO> GetAllPayments()
    {
        try
        {
            return GetListData<PAY_PaymentListDTO>("EXEC GetAllPayments");
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool RecordPayment(int orderId, decimal amount, PaymentMethod method, string? transactionId, string userName)
    {
        try
        {
            using var _dbContext = NewContext();
            if (amount <= 0) throw new InvalidOperationException("Payment amount must be greater than zero.");

            var order = _dbContext.ORD_Orders.Find(orderId)
                        ?? throw new InvalidOperationException("Order not found.");

            _dbContext.PAY_Payments.Add(new PAY_Payment
            {
                OrderId = orderId,
                Amount = amount,
                PaymentMethod = method,
                TransactionId = transactionId,
                Status = "Completed",
                PaidAt = DateTime.Now,
                PaidBy = userName,
                RecordedBy = userName,
                RecordedOn = DateTime.Now
            });

            var paid = _dbContext.PAY_Payments.Where(p => p.OrderId == orderId).Sum(p => p.Amount) + amount;
            order.PaymentStatus = paid >= order.TotalAmount ? PaymentStatus.Paid : PaymentStatus.Partial;

            _dbContext.ADM_AuditLogs.Add(new Domain.ADM.ADM_AuditLog
            {
                EntityName = nameof(PAY_Payment),
                EntityId = orderId.ToString(),
                Action = "PaymentRecorded",
                OldValues = order.PaymentStatus.ToString(),
                NewValues = $"{amount:C} by {userName}",
                UserId = userName,
                Timestamp = DateTime.Now,
                RecordedOn = DateTime.Now,
                RecordedBy = userName
            });
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion Payment

    #region Discount

    public IList<PAY_DiscountListDTO> GetAllDiscounts()
    {
        try
        {
            var result = GetListData<PAY_DiscountListDTO>("EXEC GetAllDiscounts");
            foreach (var item in result)
            {
                if (int.TryParse(item.DiscountType, out var type) && Enum.IsDefined(typeof(DiscountType), type))
                    item.DiscountType = ((DiscountType)type).ToString();
                if (int.TryParse(item.Scope, out var scope) && Enum.IsDefined(typeof(DiscountScope), scope))
                    item.Scope = ((DiscountScope)scope).ToString();
            }
            return result;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public PAY_Discount? GetDiscount(int discountId)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.PAY_Discounts.FirstOrDefault(c => c.Id == discountId);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public int CreateDiscount(PAY_Discount entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.PAY_Discounts.Add(entity);
            _dbContext.SaveChanges();
            return entity.Id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateDiscount(PAY_Discount entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.PAY_Discounts.Update(entity);
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public decimal CalculateDiscount(int discountId, decimal subTotal, string roleName, string userName)
    {
        try
        {
            using var _dbContext = NewContext();
            var discount = _dbContext.PAY_Discounts.FirstOrDefault(c => c.Id == discountId);
            if (discount is null || !discount.IsActive) return 0m;
            if (DateTime.Now < discount.ValidFrom || DateTime.Now > discount.ValidTo) return 0m;
            if (subTotal < discount.MinPurchaseAmount) return 0m;
            if (!string.IsNullOrWhiteSpace(discount.ApplicableRole) &&
                !string.Equals(discount.ApplicableRole, roleName, StringComparison.OrdinalIgnoreCase))
                return 0m;

            var value = discount.DiscountType == DiscountType.Percentage
                ? subTotal * discount.Value / 100m
                : discount.Value;

            if (discount.MaxDiscountAmount > 0) value = Math.Min(value, discount.MaxDiscountAmount);
            value = Math.Min(value, subTotal);

            if (string.Equals(roleName, "Cashier", StringComparison.OrdinalIgnoreCase))
                value = Math.Min(value, subTotal * AppConstants.DefaultCashierDiscountPercent / 100m);

            return Math.Round(value, 2);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion Discount
}
