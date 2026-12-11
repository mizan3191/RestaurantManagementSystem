namespace Restaurant.Domain.ORD;

/// <summary>
/// Pure money arithmetic for an order. Kept out of the manager so it can be unit-tested
/// and so the POS, the storefront and <c>ORDOrderManager.CreateOrder</c> all agree.
/// </summary>
public static class ORD_Pricing
{
    /// <summary>The tax rate applied when the caller does not supply one (5%).</summary>
    public const decimal DefaultTaxRate = 0.05m;

    /// <summary>One line's gross amount before any discount.</summary>
    public static decimal LineGross(decimal unitPrice, int quantity) => unitPrice * quantity;

    /// <summary>
    /// Spreads an order-level discount across the lines so a receipt can print a per-line
    /// discount. Each line takes at most its own gross, <b>including the last one</b> — so a
    /// line can never end up with a negative total. Whatever cannot be absorbed stays at the
    /// order level (the order total is already computed from the requested discount).
    /// </summary>
    /// <returns>The amount actually allocated, line by line, in the same order as <paramref name="lineGrosses"/>.</returns>
    public static IReadOnlyList<decimal> AllocateDiscount(IReadOnlyList<decimal> lineGrosses, decimal discount)
    {
        var shares = new decimal[lineGrosses.Count];
        if (discount <= 0m) return shares;

        var remaining = discount;
        for (var i = 0; i < lineGrosses.Count && remaining > 0m; i++)
        {
            var gross = Math.Max(0m, lineGrosses[i]);
            var share = Math.Min(remaining, gross);
            shares[i] = share;
            remaining -= share;
        }
        return shares;
    }

    /// <summary>Tax on the discounted subtotal.</summary>
    public static decimal Tax(decimal subTotal, decimal discount, decimal taxRate) =>
        (subTotal - discount) * taxRate;

    /// <summary>What the customer owes: subtotal − discount + tax.</summary>
    public static decimal Total(decimal subTotal, decimal discount, decimal taxRate) =>
        subTotal - discount + Tax(subTotal, discount, taxRate);

    /// <summary>Validates the discount against the bill and returns it, or throws.</summary>
    public static decimal ValidateDiscount(decimal discount, decimal subTotal)
    {
        if (discount < 0m)
            throw new InvalidOperationException("Discount cannot be negative.");
        if (discount > subTotal)
            throw new InvalidOperationException("Discount cannot exceed the subtotal.");
        return discount;
    }

    /// <summary>Validates a tax rate in the [0, 1] range and returns it, or throws.</summary>
    public static decimal ValidateTaxRate(decimal taxRate)
    {
        if (taxRate < 0m || taxRate > 1m)
            throw new InvalidOperationException("Tax rate must be between 0% and 100%.");
        return taxRate;
    }
}
