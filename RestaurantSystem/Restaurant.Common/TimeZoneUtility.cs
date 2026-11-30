namespace Restaurant.Common;

public static class TimeZoneUtility
{
    public static DateTime DateTimeNow => DateTime.Now;

    public static string DateTimeNowString => DateTime.Now.ToString("yyyyMMdd-HHmmss");

    public static string FileDateString => DateTime.Now.ToString("dd-MMM-yyyy");
}
