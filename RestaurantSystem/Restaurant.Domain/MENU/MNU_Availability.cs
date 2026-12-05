namespace Restaurant.Domain.MENU;

/// <summary>
/// Daily serving-window rules shared by the customer menu, POS and order manager.
/// A missing start/end simply means "from midnight" / "until midnight".
/// A window that crosses midnight (for example 22:00 – 02:00) is supported.
/// </summary>
public static class MNU_Availability
{
    public static bool IsAvailableAt(TimeSpan? availableFrom, TimeSpan? availableTo, TimeSpan now)
    {
        if (!availableFrom.HasValue && !availableTo.HasValue)
            return true;

        var from = availableFrom ?? TimeSpan.Zero;
        var to = availableTo ?? TimeSpan.FromDays(1);

        if (from == to)
            return true;

        return from < to
            ? now >= from && now < to
            : now >= from || now < to;
    }

    public static string DescribeWindow(TimeSpan? availableFrom, TimeSpan? availableTo)
    {
        if (!availableFrom.HasValue && !availableTo.HasValue)
            return "All day";

        var from = availableFrom ?? TimeSpan.Zero;
        var to = availableTo ?? TimeSpan.FromDays(1);

        if (from == to)
            return "All day";

        if (availableFrom.HasValue && !availableTo.HasValue)
            return $"From {Format(from)}";

        if (!availableFrom.HasValue && availableTo.HasValue)
            return $"Until {Format(to)}";

        return $"{Format(from)} – {Format(to)}";
    }

    public static string Format(TimeSpan value)
    {
        if (value >= TimeSpan.FromDays(1))
            return "12:00 AM";

        return DateTime.Today.Add(value).ToString("h:mm tt");
    }
}
