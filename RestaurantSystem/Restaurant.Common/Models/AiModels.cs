using System.Globalization;
using System.Text;

namespace Restaurant.Common;

/// <summary>
/// Configuration for the read-only AI analysis assistant. The feature works without any
/// provider (deterministic DB answers); a Gemini/OpenAI key only adds a written summary.
/// </summary>
public sealed class AiSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>"Gemini", "OpenAI" or "" (offline — DB headline only).</summary>
    public string Provider { get; set; } = "Gemini";

    /// <summary>Never commit a real key. Set it with the AI__ApiKey environment variable.</summary>
    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = "gemini-3.5-flash-lite";

    /// <summary>Empty uses the official provider endpoint.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 30;

    public bool HasProvider =>
        Enabled && !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(Provider);
}

/// <summary>One rendered table inside an AI answer.</summary>
public sealed class AiTable
{
    public string Title { get; set; } = string.Empty;
    public List<string> Columns { get; set; } = new();
    public List<List<string>> Rows { get; set; } = new();
    public string? Footer { get; set; }
}

/// <summary>
/// Result of one read-only analytics tool. The headline is always generated from the database,
/// so the answer is still correct when no AI provider is configured.
/// </summary>
public sealed class AiToolResult
{
    public string Tool { get; set; } = string.Empty;
    public string RangeLabel { get; set; } = string.Empty;
    public string Headline { get; set; } = string.Empty;
    public List<AiTable> Tables { get; set; } = new();
    public int RowCount { get; set; }
    public string DataJson { get; set; } = "{}";

    /// <summary>True when the question named something the catalogue could not match.</summary>
    public bool NotFound { get; set; }

    /// <summary>Extra safe note shown under the answer (policy or data limitation).</summary>
    public string? Note { get; set; }
}

/// <summary>Final chat answer returned to the page.</summary>
public sealed class AiChatReply
{
    public string Answer { get; set; } = string.Empty;
    public string Tool { get; set; } = string.Empty;
    public string RangeLabel { get; set; } = string.Empty;
    public List<AiTable> Tables { get; set; } = new();
    public bool Refused { get; set; }
    public bool UsedProvider { get; set; }
    public long ElapsedMs { get; set; }
    public string? Note { get; set; }
}

/// <summary>Bangla number, money and date formatting shared by every tool.</summary>
public static class AiText
{
    private static readonly string[] s_Months =
    {
        "জানুয়ারি", "ফেব্রুয়ারি", "মার্চ", "এপ্রিল", "মে", "জুন",
        "জুলাই", "আগস্ট", "সেপ্টেম্বর", "অক্টোবর", "নভেম্বর", "ডিসেম্বর"
    };

    public static string Number(long value) => ToBangla(value.ToString("N0", CultureInfo.InvariantCulture));

    public static string Number(int value) => Number((long)value);

    public static string Number(decimal value)
    {
        var text = value == Math.Truncate(value)
            ? value.ToString("N0", CultureInfo.InvariantCulture)
            : value.ToString("N2", CultureInfo.InvariantCulture);
        return ToBangla(text);
    }

    public static string Money(decimal value) => "৳" + Number(value);

    public static string Percent(decimal value) => Number(Math.Round(value, 1)) + "%";

    /// <summary>Calendar year without thousands grouping ("২০২৬", never "২,০২৬").</summary>
    public static string Year(int value) => ToBangla(value.ToString(CultureInfo.InvariantCulture));

    public static string Date(DateTime value) =>
        $"{Number(value.Day)} {s_Months[value.Month - 1]} {Year(value.Year)}";

    public static string MonthYear(DateTime value) =>
        $"{s_Months[value.Month - 1]} {Year(value.Year)}";

    public static string ShortDate(DateTime value) =>
        $"{Number(value.Day)} {s_Months[value.Month - 1]}";

    /// <summary>Longest label a single table cell should hold before the UI wraps it.</summary>
    public static string Trim(string? value, int max = 60)
    {
        if (string.IsNullOrWhiteSpace(value)) return "—";
        var text = value.Trim();
        return text.Length <= max ? text : text[..(max - 1)] + "…";
    }

    private static string ToBangla(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            builder.Append(c switch
            {
                '0' => '০', '1' => '১', '2' => '২', '3' => '৩', '4' => '৪',
                '5' => '৫', '6' => '৬', '7' => '৭', '8' => '৮', '9' => '৯',
                _ => c
            });
        }

        return builder.ToString();
    }
}
