using System;

namespace Restaurant.Domain.ORD;

/// <summary>
/// Shared rules for the two online fulfilment paths:
/// self-pickup (Parcel) and home delivery.
/// </summary>
public static class ORD_Fulfillment
{
    /// <summary>How long a ready pickup order is held for the customer.</summary>
    public const int PickupHoldHours = 8;

    /// <summary>Kitchen lead time before the earliest selectable pickup slot.</summary>
    public const int MinimumPickupLeadMinutes = 30;

    /// <summary>How far in advance a pickup time can be booked.</summary>
    public const int MaxPickupDaysAhead = 7;

    public static bool IsPickup(OrderType orderType) => orderType == OrderType.Parcel;

    public static string Label(OrderType orderType) => orderType switch
    {
        OrderType.Parcel => "Self pickup",
        OrderType.Delivery => "Home delivery",
        OrderType.DineIn => "Dine-in",
        _ => orderType.ToString()
    };

    public static string ShortLabel(OrderType orderType) => orderType switch
    {
        OrderType.Parcel => "Pickup",
        OrderType.Delivery => "Delivery",
        OrderType.DineIn => "Dine-in",
        _ => orderType.ToString()
    };

    public static string Icon(OrderType orderType) => orderType switch
    {
        OrderType.Parcel => "◈",
        OrderType.Delivery => "➤",
        _ => "◉"
    };

    public static string PaymentPolicy(OrderType orderType) => orderType switch
    {
        OrderType.Parcel => "Pay online in advance — cash on pickup is not available.",
        OrderType.Delivery => "Pay online now or choose cash on delivery.",
        _ => "Pay at the counter."
    };

    /// <summary>The hold deadline is anchored to the moment the kitchen marks the order ready.</summary>
    public static DateTime PickupDeadlineFrom(DateTime readyAt) => readyAt.AddHours(PickupHoldHours);

    /// <summary>Rounds up to the next 15-minute boundary so slots look tidy.</summary>
    public static DateTime RoundUpToQuarterHour(DateTime value)
    {
        var remainder = value.Minute % 15;
        var add = remainder == 0 ? 0 : 15 - remainder;
        var rounded = new DateTime(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0).AddMinutes(add);
        return rounded;
    }

    public static DateTime EarliestPickupAt(DateTime now) =>
        RoundUpToQuarterHour(now.AddMinutes(MinimumPickupLeadMinutes));

    /// <summary>
    /// A pickup code the customer shows at the counter. Uses an unambiguous
    /// alphabet (no 0/O/I/1) so it is easy to read aloud.
    /// </summary>
    public static string NewPickupCode()
    {
        const string alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
        Span<char> code = stackalloc char[6];
        for (var i = 0; i < code.Length; i++)
            code[i] = alphabet[Random.Shared.Next(alphabet.Length)];
        return new string(code);
    }

    public static string HoldWindowText =>
        $"We hold ready pickup orders for {PickupHoldHours} hours.";

    /// <summary>
    /// Reads the add-on id list off an order item. The column holds a JSON array
    /// of ids, but older rows were written as a comma separated string, so both
    /// shapes are accepted here.
    /// </summary>
    public static IReadOnlyList<int> ParseAddonIds(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<int>();

        var raw = json.Trim();
        if (raw.StartsWith('[')) raw = raw.Trim('[', ']');

        var result = new List<int>();
        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, out var id) && id > 0) result.Add(id);
        }
        return result;
    }
}
