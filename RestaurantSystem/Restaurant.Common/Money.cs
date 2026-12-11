using System.Globalization;

namespace Restaurant.Common;

/// <summary>
/// One place that decides how money looks. Every screen formats through this so the currency
/// symbol, the decimal digits and the group separator can never disagree between the staff
/// back-office and the storefront.
/// </summary>
public static class Money
{
    /// <summary>Taka. Change this (or the culture in <see cref="ApplyCulture"/>) to rebrand.</summary>
    public const string CurrencySymbol = "৳";

    /// <summary>Culture used for every money/date format in the app.</summary>
    public const string CultureName = "en-US";

    private static readonly NumberFormatInfo s_Format = BuildFormat();

    private static NumberFormatInfo BuildFormat()
    {
        var format = (NumberFormatInfo)CultureInfo.GetCultureInfo(CultureName).NumberFormat.Clone();
        format.CurrencySymbol = CurrencySymbol;
        format.CurrencyDecimalDigits = 2;
        format.CurrencyPositivePattern = 0; // ৳1,234.50
        format.CurrencyNegativePattern = 1; // -৳1,234.50
        return NumberFormatInfo.ReadOnly(format);
    }

    /// <summary>`1234.5` → `৳1,234.50`.</summary>
    public static string Format(decimal value) => value.ToString("C", s_Format);

    /// <summary>`1234.5` → `1,234.50` (no symbol — for inputs, exports and tight table cells).</summary>
    public static string FormatPlain(decimal value) => value.ToString("N2", s_Format);

    /// <summary>Pins the thread culture so `ToString("C")` and `ToString("N2")` agree app-wide.</summary>
    public static void ApplyCulture()
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo(CultureName).Clone();
        culture.NumberFormat = s_Format;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }
}
