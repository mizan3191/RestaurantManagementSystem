using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Restaurant.Common;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.ADM;
using Restaurant.Domain.ADM;

namespace Restaurant.Web.Services;

public interface IAiAnalyticsService
{
    /// <summary>
    /// Answers one admin question from read-only database aggregates. The provider (Gemini/OpenAI)
    /// is optional: when it is unavailable the deterministic DB headline is returned instead.
    /// </summary>
    Task<AiChatReply> AskAsync(string question, string userName, CancellationToken cancellationToken = default);
}

public sealed class AiAnalyticsService(
    IADMAiAnalytics analytics,
    IHttpClientFactory httpClientFactory,
    IOptions<AiSettings> settings,
    IDbContextFactory<RestaurantDbConModel> contextFactory,
    IDbLogger logger) : IAiAnalyticsService
{
    private readonly IADMAiAnalytics m_Analytics = analytics;
    private readonly IHttpClientFactory m_HttpFactory = httpClientFactory;
    private readonly AiSettings m_Settings = settings.Value;
    private readonly IDbContextFactory<RestaurantDbConModel> m_ContextFactory = contextFactory;
    private readonly IDbLogger m_Log = logger;

    private static readonly string[] SalesWords =
    {
        "bikri", "bikry", "bikroy", "sell", "sold", "sale", "sales", "revenue",
        "bikri holo", "taka holo", "koto taka", "ay", "আয়", "বিক্রি", "বিক্রয়", "রাজস্ব"
    };

    private static readonly string[] StatusWords =
    {
        "pending", "preparing", "ready", "out for delivery", "delivery er jonno",
        "delivery er jonne", "delivery er pothe", "delivery pothe", "delivery te",
        "pothe", "on the way", "niye ber", "ber hoyche", "self pickup", "pickup",
        "parcel", "dine in", "dine-in", "kitchen", "kicen", "kichen", "khabar deya hoy nai",
        "order status", "status", "cancel hoyche", "cancelled", "canceled", "batil",
        "পেন্ডিং", "প্রস্তুত", "রেডি", "ডেলিভারি", "বাতিল", "কিচেন", "রান্না", "স্ট্যাটাস"
    };

    private static readonly string[] ExpenseWords =
    {
        "bajar", "purchase", "expense", "khoroch", "kroy", "kenakata",
        "খরচ", "বাজার", "কেনাকাটা", "ক্রয়"
    };

    /// <summary>Question fillers stripped before a product/category lookup.</summary>
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "order", "orders", "koto", "koyta", "kotoguli", "kotogulo", "koy", "guli", "gulo",
        "bikri", "bikry", "bikroy", "sell", "sold", "sale", "sales", "revenue", "report",
        "summary", "saransho", "hisab", "item", "items", "food", "foods", "khabar", "khaddo",
        "menu", "restaurant", "today", "aj", "ajke", "kal", "gotokal", "yesterday", "last",
        "din", "day", "days", "week", "saptah", "month", "mas", "year", "bochor", "time",
        "somoy", "now", "ekn", "ache", "achhe", "hoy", "hoye", "hoyche", "hoyeche", "holo",
        "hocche", "kore", "kora", "korte", "korche", "kena", "kina", "kroy", "bajar",
        "total", "taka", "tk", "plate", "piece", "pis", "unit", "units", "beshi", "kom",
        "top", "most", "best", "available", "availability", "kun", "kon", "which", "what",
        "how", "many", "please", "show", "dao", "daw", "dekhaw", "dekhao", "bolo", "janaw",
        "and", "or", "the", "of", "in", "on", "at", "for", "from", "to", "is", "are",
        "was", "were", "er", "e", "o", "ar", "ta", "ti", "guli", "gulo", "diye",
        "kobe", "kokhon", "kakhon", "keno", "kivabe", "kibhabe", "kemon", "kotota",
        "kototuku", "kotokhon", "kothay", "kothae", "hocche", "hoyto", "ekhon",
        "কবে", "কখন", "কেন", "কীভাবে", "কিভাবে", "কেমন", "কতটা", "কোথায়", "এখন",
        "কোন", "কোনো", "কোনগুলো", "কী", "কি", "খাবার", "খাবারের", "পাওয়া", "যাচ্ছে",
        "যায়", "যায়না", "আছে", "নেই", "দাও", "দেখাও", "বলো", "সব", "সবচেয়ে",
        "january", "february", "march", "april", "may", "june", "july", "august",
        "september", "october", "november", "december", "jan", "feb", "mar", "apr",
        "jun", "jul", "aug", "sep", "sept", "oct", "nov", "dec"
    };

    private static readonly string[] BannedSummaryTokens =
    {
        "```", "\"period\"", "\"orders\"", "\"revenue\"", "\"items\"", "\"units\"",
        "unitsSold", "dataJson", "byType", "byDay", "here is the", "based on the data",
        "as an ai", "the data shows", "{", "}"
    };

    private static readonly (string English, string Bangla)[] Anglicisms =
    {
        ("orders", "অর্ডার"), ("order", "অর্ডার"), ("sales", "বিক্রি"), ("sale", "বিক্রি"),
        ("revenue", "রাজস্ব"), ("profit", "লাভ"), ("loss", "ক্ষতি"), ("pending", "পেন্ডিং"),
        ("ready", "রেডি"), ("preparing", "প্রস্তুত হচ্ছে"), ("delivery", "ডেলিভারি"),
        ("customers", "কাস্টমার"), ("customer", "কাস্টমার"), ("today", "আজ"),
        ("total", "মোট"), ("items", "আইটেম"), ("item", "আইটেম"), ("units", "ইউনিট"),
        ("unit", "ইউনিট"), ("payment", "পেমেন্ট"), ("cash", "ক্যাশ"), ("online", "অনলাইন"),
        ("tables", "টেবিল"), ("table", "টেবিল"), ("stock", "স্টক"), ("expenses", "খরচ"),
        ("expense", "খরচ"), ("purchases", "বাজার"), ("purchase", "বাজার"),
        ("available", "পাওয়া যাচ্ছে"), ("cancelled", "বাতিল"), ("canceled", "বাতিল")
    };

    public async Task<AiChatReply> AskAsync(string question, string userName, CancellationToken cancellationToken = default)
    {
        var started = Stopwatch.StartNew();
        var raw = (question ?? string.Empty).Trim();
        if (raw.Length == 0)
            return HelpReply(started);

        if (raw.Length > 500) raw = raw[..500];
        var q = NormalizeText(raw);

        if (IsWriteRequest(q))
        {
            await AuditAsync(userName, "DENIED", raw, "write", cancellationToken);
            return new AiChatReply
            {
                Answer = "দুঃখিত, আমি শুধু পড়তে পারি — কোনো ডেটা যোগ, বদল বা মুছে ফেলতে পারি না। " +
                         "বিক্রি, অর্ডার স্ট্যাটাস, খরচ, লাভ, টেবিল বা কাস্টমার বিশ্লেষণ জিজ্ঞেস করতে পারেন।",
                Tool = "Policy",
                Refused = true,
                ElapsedMs = started.ElapsedMilliseconds
            };
        }

        if (IsPiiRequest(q))
        {
            await AuditAsync(userName, "DENIED", raw, "pii", cancellationToken);
            return new AiChatReply
            {
                Answer = "কাস্টমারের ফোন নম্বর, ঠিকানা, ইমেইল বা পেমেন্ট ট্রানজেকশন আইডি আমি দেখাই না। " +
                         "চাইলে এলাকাভিত্তিক অর্ডার সংখ্যা, রিপিট কাস্টমার বা কে বেশি বাতিল করেছে — এমন সারাংশ বলতে পারি।",
                Tool = "Policy",
                Refused = true,
                ElapsedMs = started.ElapsedMilliseconds
            };
        }

        if (IsGreeting(q))
            return HelpReply(started);

        if (IsStockRequest(q))
        {
            await AuditAsync(userName, "READ", raw, "Stock", cancellationToken);
            return new AiChatReply
            {
                Answer = "দুঃখিত, এই অ্যাপে ইনগ্রেডিয়েন্ট/স্টক লেজার নেই — তাই \"কত কেজি মুরগি বাকি আছে\" বা " +
                         "\"কতটা কাঁচামাল স্টকে আছে\" এমন প্রশ্নের সঠিক উত্তর ডেটাবেসে নেই। " +
                         "বানানো সংখ্যা আমি দিই না।\n\n" +
                         "তবে কোন দিন কত টাকার বাজার/ক্রয় হয়েছে, খরচ ও লাভ কত — এগুলো বলতে পারি। " +
                         "ভবিষ্যতে ইনভেন্টরি মডিউল যোগ হলে স্টকের হিসাবও আসতে পারবে।",
                Tool = "Stock",
                Note = "স্টক ট্র্যাকিং এখনো নেই; শুধু ক্রয়/বাজারের হিসাব আছে।",
                ElapsedMs = started.ElapsedMilliseconds
            };
        }

        AiToolResult result;
        try
        {
            var range = ParseRange(q);
            result = await DispatchAsync(q, raw, range);
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(userName, ex.ToString(), "/ADM/AiAnalysis");
            return new AiChatReply
            {
                Answer = "দুঃখিত, ডেটা পড়তে সমস্যা হয়েছে। বিস্তারিত Error Logs-এ লেখা হয়েছে — একটু পরে আবার চেষ্টা করুন।",
                Tool = "Error",
                ElapsedMs = started.ElapsedMilliseconds
            };
        }

        var summary = await TrySummarizeAsync(raw, result, cancellationToken);
        await AuditAsync(userName, "READ", raw, result.Tool, cancellationToken);

        return new AiChatReply
        {
            Answer = summary ?? result.Headline,
            Tool = result.Tool,
            RangeLabel = result.RangeLabel,
            Tables = result.Tables,
            UsedProvider = summary is not null,
            Note = result.Note,
            ElapsedMs = started.ElapsedMilliseconds
        };
    }

    // ── Intent routing ──────────────────────────────────────────────────

    private async Task<AiToolResult> DispatchAsync(string q, string raw, DateRange range)
    {
        if (HasAny(q, "available", "availability", "kun kun food", "kon kon food",
                "kun time", "kon time", "khula", "bondho", "খোলা", "বন্ধ", "পাওয়া যায়",
                "কোন খাবার", "কখন কোন"))
        {
            var named = ExtractItemName(raw);
            return await m_Analytics.GetMenuAvailabilityAsync(named);
        }

        if (HasAny(q, "customer", "customers", "user", "users", "repeat", "regular",
                "abar order", "কাস্টমার", "গ্রাহক", "রিপিট", "বারবার"))
            return await m_Analytics.GetCustomerInsightsAsync(range.From, range.ToExclusive, range.Label);

        if (HasAny(q, "area", "elaka", "এলাকা", "location", "lokasyon", "kothay theke",
                "কোথা থেকে", "address", "ঠিকানা", "landmark"))
            return await m_Analytics.GetDeliveryAreaAsync(range.From, range.ToExclusive, range.Label);

        if (HasAny(q, "payment", "payments", "cash", "card", "online", "bkash", "nagad",
                "paid", "baki", "due", "পেমেন্ট", "ক্যাশ", "বাকি"))
            return await m_Analytics.GetPaymentMixAsync(range.From, range.ToExclusive, range.Label);

        if (HasAny(q, "table", "tables", "tebil", "টেবিল", "khali", "free", "occupied", "seat", "আসন"))
            return await m_Analytics.GetTableStatusAsync();

        if (HasAny(q, StatusWords))
        {
            // "aj koto taka bikri holo" means sales, not order status.
            var salesQuestion = HasAny(q, SalesWords);
            var statusSpecific = HasAny(q, "pending", "preparing", "ready", "out for delivery",
                "niye ber", "ber hoyche", "self pickup", "pickup", "parcel", "dine in", "dine-in",
                "kitchen", "kicen", "kichen", "khabar deya hoy nai", "order status", "cancel",
                "cancelled", "canceled", "batil", "pothe", "on the way", "delivery te",
                "পেন্ডিং", "প্রস্তুত", "রেডি", "ডেলিভারি", "বাতিল", "কিচেন", "রান্না", "স্ট্যাটাস");

            if (!salesQuestion || statusSpecific)
                return await m_Analytics.GetOrderStatusSummaryAsync(range.From, range.ToExclusive, range.Label);
        }

        if (HasAny(q, ExpenseWords))
            return await m_Analytics.GetExpenseSummaryAsync(range.From, range.ToExclusive, range.Label);

        if (HasAny(q, "profit", "labh", "lave", "loss", "লাভ", "ক্ষতি", "মুনাফা"))
            return await m_Analytics.GetProfitAsync(range.From, range.ToExclusive, range.Label);

        if (HasAny(q, "top", "most", "best", "beshi bikri", "beshi sell", "beshi sold",
                "sobcheye beshi", "সবচেয়ে বেশি", "kun food beshi", "kon khabar beshi"))
            return await m_Analytics.GetTopItemsAsync(range.From, range.ToExclusive, range.Label);

        if (HasAny(q, SalesWords))
        {
            var named = ExtractItemName(raw);
            if (!string.IsNullOrWhiteSpace(named))
                return await m_Analytics.GetItemSalesAsync(range.From, range.ToExclusive, range.Label, named);

            return await m_Analytics.GetSalesSummaryAsync(range.From, range.ToExclusive, range.Label);
        }

        if (HasAny(q, "order", "orders", "অর্ডার"))
        {
            var named = ExtractItemName(raw);
            if (!string.IsNullOrWhiteSpace(named))
                return await m_Analytics.GetItemSalesAsync(range.From, range.ToExclusive, range.Label, named);

            return await m_Analytics.GetSalesSummaryAsync(range.From, range.ToExclusive, range.Label);
        }

        return await OverviewAsync(range);
    }

    /// <summary>Unrecognised question → a small, safe snapshot instead of an invented answer.</summary>
    private async Task<AiToolResult> OverviewAsync(DateRange range)
    {
        var salesTask = m_Analytics.GetSalesSummaryAsync(range.From, range.ToExclusive, range.Label);
        var statusTask = m_Analytics.GetOrderStatusSummaryAsync(range.From, range.ToExclusive, range.Label);
        var expenseTask = m_Analytics.GetExpenseSummaryAsync(range.From, range.ToExclusive, range.Label);

        await Task.WhenAll(salesTask, statusTask, expenseTask);
        var sales = await salesTask;
        var status = await statusTask;
        var expense = await expenseTask;

        return new AiToolResult
        {
            Tool = "Overview",
            RangeLabel = range.Label,
            Headline = $"{sales.Headline} {status.Headline} {expense.Headline}",
            Tables = sales.Tables.Take(1)
                .Concat(status.Tables.Take(1))
                .Concat(expense.Tables.Take(1))
                .ToList(),
            RowCount = sales.RowCount + status.RowCount + expense.RowCount,
            Note = "প্রশ্নটি নির্দিষ্টভাবে বোঝা যায়নি, তাই বিক্রি + অর্ডার + খরচের সারসংক্ষেপ দেখানো হলো। " +
                   "চাইলে নির্দিষ্ট খাবার, এলাকা, কাস্টমার বা সময় লিখে জিজ্ঞেস করুন।",
            DataJson = JsonSerializer.Serialize(new
            {
                period = range.Label,
                sales = sales.DataJson,
                status = status.DataJson,
                expense = expense.DataJson
            })
        };
    }

    // ── Question helpers ────────────────────────────────────────────────

    private static bool IsWriteRequest(string q) => HasAny(q,
        "delete", "remove", "update", "insert", "drop", "truncate", "alter", "modify",
        "change kore", "change koro", "edit kore", "edit koro", "add kore", "add koro",
        "muchiye", "muche", "ডিলিট", "মুছে", "যোগ কর", "পরিবর্তন কর", "আপডেট", "বদলে",
        "cancel kore dao", "cancel koro", "cancel kore den", "batil kore dao", "বাতিল করে দাও");

    private static bool IsPiiRequest(string q) => HasAny(q,
        "phone", "mobile", "contact number", "phone number", "email", "password",
        "transaction", "trx", "bkash number", "nagad number", "customer er number",
        "address dao", "address bolo", "full address", "thikana dao", "ঠিকানা দাও",
        "ফোন নম্বর", "মোবাইল", "ইমেইল", "পাসওয়ার্ড", "ট্রানজেকশন");

    private static bool IsGreeting(string q) =>
        q.Length <= 30 && HasAny(q, "hi", "hello", "hey", "salam", "assalam", "asalam",
            "help", "ki korte paro", "ki korte parbe", "tumi ki paro", "সালাম", "হ্যালো", "সাহায্য");

    private static bool IsStockRequest(string q) => HasAny(q,
        "stock", "inventory", "ingredient", "raw material", "upokoron",
        "kg baki", "kg ache", "kg ase", "liter baki", "gram baki",
        "স্টক", "মজুদ", "ইনভেন্টরি", "কেজি বাকি", "কেজি আছে", "লিটার বাকি", "কাঁচামাল", "উপকরণ");

    private static string? ExtractItemName(string raw)
    {
        var tokens = NormalizeText(raw).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var kept = new List<string>();
        foreach (var token in tokens)
        {
            if (StopWords.Contains(token)) continue;
            if (token.All(char.IsDigit)) continue;
            if (token.Length <= 1) continue;
            kept.Add(token);
        }

        return kept.Count == 0 ? null : string.Join(' ', kept);
    }

    private static bool HasAny(string text, params string[] needles)
    {
        foreach (var needle in needles)
        {
            if (string.IsNullOrWhiteSpace(needle)) continue;
            if (needle.Contains(' '))
            {
                if (text.Contains(needle, StringComparison.Ordinal)) return true;
                continue;
            }

            if (Regex.IsMatch(text,
                    $@"(?<![\p{{L}}\p{{N}}\p{{M}}]){Regex.Escape(needle)}(?![\p{{L}}\p{{N}}\p{{M}}])",
                    RegexOptions.IgnoreCase))
                return true;
        }

        return false;
    }

    private static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var folded = value.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        return Regex.Replace(folded, @"[^\p{L}\p{Nd}\p{M}]+", " ").Trim();
    }

    // ── Date range parsing ──────────────────────────────────────────────

    private sealed record DateRange(DateTime From, DateTime ToExclusive, string Label);

    private static DateRange ParseRange(string q)
    {
        var today = DateTime.Today;
        var text = LatinDigits(q);

        if (HasAny(text, "today", "ajke", "ajker", "aajker", "ajkar", "আজ", "আজকের") ||
            Regex.IsMatch(text, @"(?<![\p{L}\p{N}\p{M}])aj(?![\p{L}\p{N}\p{M}])"))
            return new DateRange(today, today.AddDays(1), $"আজ, {AiText.Date(today)}");

        if (HasAny(text, "gotokal", "gotokaler", "kalker", "yesterday", "গতকাল", "গতকালের") ||
            Regex.IsMatch(text, @"(?<![\p{L}\p{N}\p{M}])kal(?![\p{L}\p{N}\p{M}])"))
            return new DateRange(today.AddDays(-1), today, $"গতকাল, {AiText.Date(today.AddDays(-1))}");

        if (HasAny(text, "last month", "previous month", "gato mas", "আগের মাস", "গত মাস"))
        {
            var start = new DateTime(today.Year, today.Month, 1).AddMonths(-1);
            return new DateRange(start, start.AddMonths(1), $"গত মাস ({AiText.MonthYear(start)})");
        }

        if (HasAny(text, "this month", "ei mas", "e mas", "current month", "chalit mas", "এই মাস"))
        {
            var start = new DateTime(today.Year, today.Month, 1);
            return new DateRange(start, start.AddMonths(1), $"এই মাস ({AiText.MonthYear(start)})");
        }

        if (HasAny(text, "this year", "ei bochor", "current year", "এই বছর"))
        {
            var start = new DateTime(today.Year, 1, 1);
            return new DateRange(start, start.AddYears(1), $"এই বছর ({AiText.Year(today.Year)})");
        }

        var explicitDate = TryExplicitDate(text, today);
        if (explicitDate.HasValue)
            return new DateRange(explicitDate.Value, explicitDate.Value.AddDays(1), AiText.Date(explicitDate.Value));

        var daysMatch = Regex.Match(text, @"(?<n>\d{1,3})\s*(?:din(?:er|e)?|days?|দিন(?:ের|ে)?)(?![\p{L}])");
        if (daysMatch.Success && int.TryParse(daysMatch.Groups["n"].Value, out var days) && days > 0)
        {
            days = Math.Min(days, 365);
            var from = today.AddDays(-(days - 1));
            return new DateRange(from, today.AddDays(1), RangeLabel(from, today, days));
        }

        if (HasAny(text, "saptah", "week", "সপ্তাহ"))
        {
            var from = today.AddDays(-6);
            return new DateRange(from, today.AddDays(1), RangeLabel(from, today, 7));
        }

        // Default: last 30 days.
        var defaultFrom = today.AddDays(-29);
        return new DateRange(defaultFrom, today.AddDays(1), RangeLabel(defaultFrom, today, 30));
    }

    private static string RangeLabel(DateTime from, DateTime toInclusive, int days)
    {
        if (from.Date == toInclusive.Date)
            return AiText.Date(from);
        return $"গত {AiText.Number(days)} দিন ({AiText.ShortDate(from)} – {AiText.Date(toInclusive)})";
    }

    private static DateTime? TryExplicitDate(string text, DateTime today)
    {
        var iso = Regex.Match(text, @"(?<y>\d{4})-(?<m>\d{1,2})-(?<d>\d{1,2})");
        if (iso.Success &&
            int.TryParse(iso.Groups["y"].Value, out var y) &&
            int.TryParse(iso.Groups["m"].Value, out var m) &&
            int.TryParse(iso.Groups["d"].Value, out var d))
            return SafeDate(y, m, d);

        var slash = Regex.Match(text, @"(?<![\d])(?<d>\d{1,2})[/-](?<m>\d{1,2})(?:[/-](?<y>\d{2,4}))?(?![\d])");
        if (slash.Success &&
            int.TryParse(slash.Groups["d"].Value, out var sd) &&
            int.TryParse(slash.Groups["m"].Value, out var sm))
        {
            var year = slash.Groups["y"].Success && int.TryParse(slash.Groups["y"].Value, out var sy)
                ? (sy < 100 ? 2000 + sy : sy)
                : today.Year;
            return SafeDate(year, sm, sd);
        }

        var dayMonth = Regex.Match(text,
            @"(?<![\d])(?<d>\d{1,2})\s+(?<mon>[a-z\u0980-\u09FF]{3,12})(?:\s+(?<y>\d{4}))?(?![\d])");
        if (dayMonth.Success &&
            int.TryParse(dayMonth.Groups["d"].Value, out var dm) &&
            TryMonth(dayMonth.Groups["mon"].Value, out var mm))
        {
            var year = dayMonth.Groups["y"].Success && int.TryParse(dayMonth.Groups["y"].Value, out var my)
                ? my
                : today.Year;
            return SafeDate(year, mm, dm);
        }

        var monthDay = Regex.Match(text,
            @"(?<mon>[a-z\u0980-\u09FF]{3,12})\s+(?<d>\d{1,2})(?:,?\s+(?<y>\d{4}))?(?![\d])");
        if (monthDay.Success &&
            TryMonth(monthDay.Groups["mon"].Value, out var m2) &&
            int.TryParse(monthDay.Groups["d"].Value, out var d2))
        {
            var year = monthDay.Groups["y"].Success && int.TryParse(monthDay.Groups["y"].Value, out var y2)
                ? y2
                : today.Year;
            return SafeDate(year, m2, d2);
        }

        return null;
    }

    private static bool TryMonth(string token, out int month)
    {
        month = token switch
        {
            "january" or "jan" or "জানুয়ারি" => 1,
            "february" or "feb" or "ফেব্রুয়ারি" => 2,
            "march" or "mar" or "মার্চ" => 3,
            "april" or "apr" or "এপ্রিল" => 4,
            "may" or "মে" => 5,
            "june" or "jun" or "জুন" => 6,
            "july" or "jul" or "জুলাই" => 7,
            "august" or "aug" or "আগস্ট" => 8,
            "september" or "sep" or "sept" or "সেপ্টেম্বর" => 9,
            "october" or "oct" or "অক্টোবর" => 10,
            "november" or "nov" or "নভেম্বর" => 11,
            "december" or "dec" or "ডিসেম্বর" => 12,
            _ => 0
        };

        return month > 0;
    }

    private static DateTime? SafeDate(int year, int month, int day)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12 || day < 1) return null;
        if (day > DateTime.DaysInMonth(year, month)) return null;
        return new DateTime(year, month, day);
    }

    private static string LatinDigits(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            builder.Append(c switch
            {
                '০' => '0', '১' => '1', '২' => '2', '৩' => '3', '৪' => '4',
                '৫' => '5', '৬' => '6', '৭' => '7', '৮' => '8', '৯' => '9',
                _ => c
            });
        }

        return builder.ToString();
    }

    // ── Optional provider summary ───────────────────────────────────────

    private async Task<string?> TrySummarizeAsync(string question, AiToolResult result, CancellationToken ct)
    {
        if (!m_Settings.HasProvider || result.NotFound) return null;

        var system =
            "তুমি একজন রেস্টুরেন্ট অ্যানালিটিক্স সহকারী। নিচের DATA-ই একমাত্র সত্য; DATA-র বাইরে কোনো সংখ্যা বা ঘটনা বানাবে না। " +
            "শুধু বাংলা (বাংলা অক্ষর) ভাষায় ২–৪ বাক্যে উত্তর দাও। ইংরেজি বিশ্লেষণ, JSON ফিল্ডের নাম বা কোড লিখবে না। " +
            "টাকার অঙ্ক ৳ চিহ্ন দিয়ে বাংলা সংখ্যায় লেখো। প্রশ্নের সাথে সম্পর্কিত সংখ্যাগুলোই বলো।";

        var payload =
            $"প্রশ্ন: {question}\n\n" +
            $"সংক্ষিপ্ত DB সারসংক্ষেপ: {result.Headline}\n\n" +
            $"TIME RANGE: {result.RangeLabel}\n" +
            $"DATA: {Truncate(result.DataJson, 6000)}";

        try
        {
            var text = m_Settings.Provider.Equals("OpenAI", StringComparison.OrdinalIgnoreCase)
                ? await CallOpenAiAsync(system, payload, ct)
                : await CallGeminiAsync(system, payload, ct);

            return CleanSummary(text, result);
        }
        catch (Exception ex)
        {
            m_Log.Warning($"AI summary skipped ({result.Tool}): {ex.Message}");
            return null;
        }
    }

    private async Task<string?> CallGeminiAsync(string system, string payload, CancellationToken ct)
    {
        var client = m_HttpFactory.CreateClient("ai");
        var baseUrl = string.IsNullOrWhiteSpace(m_Settings.BaseUrl)
            ? "https://generativelanguage.googleapis.com/v1beta"
            : m_Settings.BaseUrl.TrimEnd('/');
        var url = $"{baseUrl}/models/{m_Settings.Model}:generateContent";

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("x-goog-api-key", m_Settings.ApiKey);
        request.Content = JsonContent.Create(new
        {
            systemInstruction = new { parts = new[] { new { text = system } } },
            contents = new[]
            {
                new { role = "user", parts = new[] { new { text = payload } } }
            },
            generationConfig = new
            {
                temperature = 0.2,
                maxOutputTokens = 400
            }
        });

        using var response = await client.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            m_Log.Warning($"Gemini summary HTTP {(int)response.StatusCode}");
            return null;
        }

        using var doc = JsonDocument.Parse(body);
        if (!doc.RootElement.TryGetProperty("candidates", out var candidates) ||
            candidates.GetArrayLength() == 0)
            return null;

        var first = candidates[0];
        if (!first.TryGetProperty("content", out var content) ||
            !content.TryGetProperty("parts", out var parts))
            return null;

        var builder = new StringBuilder();
        foreach (var part in parts.EnumerateArray())
        {
            if (part.TryGetProperty("thought", out var thought) &&
                thought.ValueKind == JsonValueKind.True)
                continue;
            if (part.TryGetProperty("text", out var textElement))
                builder.Append(textElement.GetString());
        }

        return builder.ToString();
    }

    private async Task<string?> CallOpenAiAsync(string system, string payload, CancellationToken ct)
    {
        var client = m_HttpFactory.CreateClient("ai");
        var baseUrl = string.IsNullOrWhiteSpace(m_Settings.BaseUrl)
            ? "https://api.openai.com/v1"
            : m_Settings.BaseUrl.TrimEnd('/');
        var url = baseUrl.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
            ? baseUrl
            : baseUrl + "/chat/completions";

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("Authorization", $"Bearer {m_Settings.ApiKey}");
        request.Content = JsonContent.Create(new
        {
            model = m_Settings.Model,
            temperature = 0.2,
            max_tokens = 400,
            messages = new[]
            {
                new { role = "system", content = system },
                new { role = "user", content = payload }
            }
        });

        using var response = await client.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            m_Log.Warning($"OpenAI summary HTTP {(int)response.StatusCode}");
            return null;
        }

        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.TryGetProperty("choices", out var choices) &&
               choices.GetArrayLength() > 0 &&
               choices[0].TryGetProperty("message", out var message) &&
               message.TryGetProperty("content", out var content)
            ? content.GetString()
            : null;
    }

    /// <summary>
    /// Rejects leaked JSON keys, English/meta reasoning and mostly-Latin replies, then normalises
    /// stray English words to Bangla. A rejected summary falls back to the clean DB headline.
    /// </summary>
    private static string? CleanSummary(string? text, AiToolResult result)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var cleaned = text.Replace("**", "").Replace("__", "").Trim();
        cleaned = Regex.Replace(cleaned, @"^#+\s*", "", RegexOptions.Multiline).Trim();
        if (cleaned.Length < 15) return null;

        foreach (var token in BannedSummaryTokens)
            if (cleaned.Contains(token, StringComparison.OrdinalIgnoreCase))
                return null;

        // Mixed script inside one word ("অর্der") looks broken.
        if (Regex.IsMatch(cleaned, @"[\u0980-\u09FF][A-Za-z]|[A-Za-z][\u0980-\u09FF]"))
            return null;

        var bengali = 0;
        var latin = 0;
        foreach (var c in cleaned)
        {
            if (!char.IsLetter(c))
            {
                if (c is >= '\u0980' and <= '\u09FF') bengali++;
                continue;
            }

            if (c is >= '\u0980' and <= '\u09FF') bengali++;
            else if (c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z')) latin++;
            else return null; // any other script means the model glitched
        }

        if (latin > 0 && bengali == 0) return null;
        if (bengali < latin * 0.8) return null;

        foreach (var (english, bangla) in Anglicisms)
            cleaned = Regex.Replace(cleaned, $@"\b{Regex.Escape(english)}\b", bangla, RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(cleaned, @"\s{2,}", " ").Trim();

        // The summary must at least mention one number that appears in the DB result,
        // otherwise the model wrote a generic sentence and the DB headline is better.
        if (!MentionsKnownNumber(cleaned, result)) return null;

        return cleaned;
    }

    private static bool MentionsKnownNumber(string summary, AiToolResult result)
    {
        var source = result.Headline + " " + result.DataJson;
        var numbers = Regex.Matches(source, @"\d+(?:\.\d+)?")
            .Select(m => m.Value)
            .Where(v => v.Length > 0)
            .ToHashSet(StringComparer.Ordinal);

        // Bengali numerals in the source/headline do not appear in DataJson, so also compare
        // the digit-only shape of the summary.
        foreach (Match match in Regex.Matches(summary, @"[\d\u09E6-\u09EF]+(?:[.,\u09E6-\u09EF]*)?"))
        {
            var normalized = new string(match.Value
                .Select(c => c is >= '\u09E6' and <= '\u09EF' ? (char)('0' + (c - '\u09E6')) : c)
                .Where(c => char.IsDigit(c))
                .ToArray());

            if (normalized.Length == 0) continue;
            if (numbers.Contains(normalized)) return true;
            if (numbers.Any(n => n.StartsWith(normalized, StringComparison.Ordinal) ||
                                 normalized.StartsWith(n, StringComparison.Ordinal)))
                return true;
        }

        return false;
    }

    // ── Audit ───────────────────────────────────────────────────────────

    private async Task AuditAsync(string userName, string action, string question, string tool,
        CancellationToken ct)
    {
        try
        {
            await using var db = await m_ContextFactory.CreateDbContextAsync(ct);
            var now = DateTime.Now;
            db.ADM_AuditLogs.Add(new ADM_AuditLog
            {
                EntityName = "AiQuery",
                EntityId = tool,
                Action = action,
                NewValues = Truncate(question, 1000),
                UserId = string.IsNullOrWhiteSpace(userName) ? "anonymous" : userName,
                Timestamp = now,
                IsActive = true,
                RecordedBy = userName,
                RecordedOn = now
            });
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            m_Log.Warning($"AI audit failed: {ex.Message}");
        }
    }

    // ── Small helpers ───────────────────────────────────────────────────

    private static AiChatReply HelpReply(Stopwatch started) => new()
    {
        Answer =
            "আমি ARVEX-এর read-only বিশ্লেষণ সহকারী। ছবি-কথার বদলে আসল ডেটাবেস থেকে উত্তর দিই — " +
            "কোনো ডেটা বদলাই না, কাস্টমারের ফোন/ঠিকানা দেখাই না।\n\n" +
            "যেমন জিজ্ঞেস করতে পারেন:\n" +
            "• আজ কত টাকা বিক্রি হলো, কতটি অর্ডার?\n" +
            "• এখন কত অর্ডার পেন্ডিং / রেডি / ডেলিভারির পথে?\n" +
            "• কতটি সেলফ পিকআপ আর কতটি ডেলিভারি বাকি?\n" +
            "• আজ কত টাকার বাজার হয়েছে, গত ৭ দিনে কত?\n" +
            "• কোন খাবার বেশি বিক্রি হচ্ছে, Biryani কত প্লেট?\n" +
            "• কোন এলাকা থেকে বেশি অর্ডার, কে রিপিট কাস্টমার?\n" +
            "• কোন খাবার এখন পাওয়া যাচ্ছে, কখন কোনটা?\n" +
            "• এই মাসের লাভ কত?",
        Tool = "Help",
        ElapsedMs = started.ElapsedMilliseconds
    };

    private static string Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? string.Empty
        : value.Length <= max ? value
        : value[..max];
}
