using FluentValidation;
using Restaurant.Domain;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Validators;

public class OrderNewValidator : AbstractValidator<ORD_Order>
{
    public OrderNewValidator()
    {
        RuleFor(o => o.OrderType).IsInEnum();
        RuleFor(o => o.TableId).NotEmpty().When(o => o.OrderType == OrderType.DineIn)
            .WithMessage("Dine-In orders require a table.");
        RuleFor(o => o.CustomerId).NotEmpty().When(o => o.OrderType == OrderType.Delivery)
            .WithMessage("Delivery orders require a customer.");
    }
}
