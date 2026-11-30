using FluentValidation;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Validators;

public class ProductEditValidator : AbstractValidator<MNU_Product>
{
    public ProductEditValidator()
    {
        RuleFor(p => p.Name).NotEmpty().MaximumLength(120);
        RuleFor(p => p.Price).GreaterThanOrEqualTo(0);
        RuleFor(p => p.CategoryId).GreaterThan(0);
    }
}
