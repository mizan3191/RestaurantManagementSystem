using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Restaurant.DataAccess.Managers.ADM;

/// <summary>
/// Read-only, aggregate-only analytics behind the admin AI assistant.
///
/// Hard rules:
///  • Only SELECT queries (COUNT / SUM / GROUP BY). No insert/update/delete.
///  • Customer phone, address and payment transaction ids never leave this class.
///  • Unknown products/categories return a "not found" result instead of a guess.
/// </summary>
public class ADMAiAnalyticsManager : BaseDataManager, IADMAiAnalytics
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>Question filler words that must never be fuzzy-matched to a dish name.</summary>
    private static readonly HashSet<string> GenericWords = new(StringComparer.Ordinal)
    {
        "order", "orders", "koto", "koyta", "kotoguli", "kotogulo", "koy", "guli", "gulo",
        "bikri", "bikry", "bikroy", "sell", "sold", "sale", "sales", "revenue", "report",
        "item", "items", "food", "foods", "khabar", "khaddo", "menu", "restaurant",
        "today", "aj", "ajke", "kal", "gotokal", "yesterday", "last", "din", "day", "days",
        "week", "saptah", "month", "mas", "year", "bochor", "time", "somoy", "now", "ekn",
        "ache", "achhe", "hoy", "hoye", "hoyche", "hoyeche", "holo", "hocche", "kore",
        "kora", "korte", "korche", "kena", "kina", "kroy", "bajar", "total", "taka", "tk",
        "plate", "piece", "pis", "unit", "units", "beshi", "kom", "top", "most", "best",
        "available", "availability", "now", "kun", "kon", "which", "what", "how", "many",
        "please", "show", "dao", "daw", "dekhaw", "dekhao", "bolo", "janaw", "and", "or",
        "the", "of", "in", "on", "at", "for", "from", "to", "is", "are", "was", "were"
    };

    public ADMAiAnalyticsManager(IDbContextFactory<RestaurantDbConModel> contextFactory)
        : base(contextFactory)
    {
    }

    // ── 1. Sales summary ────────────────────────────────────────────────
    public async Task<AiToolResult> GetSalesSummaryAsync(DateTime from, DateTime toExclusive, string rangeLabel)
    {
        using var db = NewContext();

        var orders = await db.ORD_Orders.AsNoTracking()
            .Where(o => o.IsActive && o.OrderStatus != OrderStatus.Cancelled &&
                        o.RecordedOn >= from && o.RecordedOn < toExclusive)
            .Select(o => new { o.Id, o.OrderType, o.TotalAmount, o.DiscountAmount, o.RecordedOn })
            .ToListAsync();

        var orderIds = orders.Select(o => o.Id).ToList();
        var units = orderIds.Count == 0
            ? 0
            : await db.ORD_OrderItems.AsNoTracking()
                .Where(i => i.IsActive && orderIds.Contains(i.OrderId))
                .SumAsync(i => (int?)i.Quantity) ?? 0;

        var collected = orderIds.Count == 0
            ? 0m
            : await db.PAY_Payments.AsNoTracking()
                .Where(p => p.IsActive && p.Status == "Completed" && orderIds.Contains(p.OrderId))
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

        var revenue = orders.Sum(o => o.TotalAmount);
        var discounts = orders.Sum(o => o.DiscountAmount);
        var average = orders.Count > 0 ? revenue / orders.Count : 0m;

        var byType = orders
            .GroupBy(o => o.OrderType)
            .Select(g => new
            {
                Type = TypeLabel(g.Key),
                Orders = g.Count(),
                Revenue = g.Sum(x => x.TotalAmount)
            })
            .OrderByDescending(x => x.Revenue)
            .ToList();

        var byDay = orders
            .GroupBy(o => o.RecordedOn.Date)
            .Select(g => new
            {
                Day = g.Key,
                Orders = g.Count(),
                Revenue = g.Sum(x => x.TotalAmount)
            })
            .OrderByDescending(x => x.Day)
            .Take(10)
            .ToList();

        var typeTable = new AiTable
        {
            Title = "ধরন অনুযায়ী বিক্রি",
            Columns = new() { "ধরন", "অর্ডার", "বিক্রি" }
        };
        foreach (var row in byType)
            typeTable.Rows.Add(new List<string> { row.Type, AiText.Number(row.Orders), AiText.Money(row.Revenue) });

        var dayTable = new AiTable
        {
            Title = "দিন অনুযায়ী (সর্বশেষ ১০ দিন)",
            Columns = new() { "তারিখ", "অর্ডার", "বিক্রি" }
        };
        foreach (var row in byDay)
            dayTable.Rows.Add(new List<string>
            {
                AiText.Date(row.Day), AiText.Number(row.Orders), AiText.Money(row.Revenue)
            });
        dayTable.Footer = $"এই সময়ে মোট {AiText.Number(orders.Count)}টি অর্ডার · {AiText.Number(units)}টি আইটেম · গড় অর্ডার {AiText.Money(average)}";

        var topType = byType.FirstOrDefault();
        var headline =
            $"{rangeLabel}: মোট {AiText.Number(orders.Count)}টি অর্ডারে বিক্রি {AiText.Money(revenue)}। " +
            $"আদায় {AiText.Money(collected)}, ডিসকাউন্ট {AiText.Money(discounts)}। " +
            (topType is null
                ? "এই সময়ে কোনো বিক্রি হয়নি।"
                : $"সবচেয়ে বেশি {topType.Type} — {AiText.Number(topType.Orders)}টি অর্ডার, {AiText.Money(topType.Revenue)}।");

        return new AiToolResult
        {
            Tool = "GetSalesSummary",
            RangeLabel = rangeLabel,
            Headline = headline,
            Tables = new() { typeTable, dayTable },
            RowCount = orders.Count,
            DataJson = JsonSerializer.Serialize(new
            {
                period = rangeLabel,
                orders = orders.Count,
                revenue,
                collected,
                discounts,
                units,
                averageOrder = average,
                byType,
                byDay
            }, JsonOptions)
        };
    }

    // ── 2. Order status / kitchen / fulfilment ──────────────────────────
    public async Task<AiToolResult> GetOrderStatusSummaryAsync(DateTime from, DateTime toExclusive, string rangeLabel)
    {
        using var db = NewContext();

        var current = await db.ORD_Orders.AsNoTracking()
            .Where(o => o.IsActive)
            .GroupBy(o => o.OrderStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        var openStatuses = new[]
        {
            OrderStatus.Pending, OrderStatus.Confirmed, OrderStatus.Preparing,
            OrderStatus.Ready, OrderStatus.OutForDelivery
        };

        var openOrders = await db.ORD_Orders.AsNoTracking()
            .Where(o => o.IsActive && openStatuses.Contains(o.OrderStatus))
            .Select(o => new { o.OrderType, o.DeliveryManId })
            .ToListAsync();

        var moves = await db.ORD_OrderStatusHistories.AsNoTracking()
            .Where(h => h.IsActive && h.ChangedAt >= from && h.ChangedAt < toExclusive)
            .GroupBy(h => h.ToStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        var placed = await db.ORD_Orders.AsNoTracking()
            .CountAsync(o => o.IsActive && o.RecordedOn >= from && o.RecordedOn < toExclusive);

        var placedByType = (await db.ORD_Orders.AsNoTracking()
                .Where(o => o.IsActive && o.OrderStatus != OrderStatus.Cancelled &&
                            o.RecordedOn >= from && o.RecordedOn < toExclusive)
                .Select(o => o.OrderType)
                .ToListAsync())
            .GroupBy(t => t)
            .ToDictionary(g => g.Key, g => g.Count());

        var cancelledOrderIds = await db.ORD_OrderStatusHistories.AsNoTracking()
            .Where(h => h.IsActive && h.ToStatus == OrderStatus.Cancelled &&
                        h.ChangedAt >= from && h.ChangedAt < toExclusive)
            .Select(h => h.OrderId)
            .Distinct()
            .ToListAsync();

        var cancelAmount = cancelledOrderIds.Count == 0
            ? 0m
            : await db.ORD_Orders.AsNoTracking()
                .Where(o => cancelledOrderIds.Contains(o.Id))
                .SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;

        var cancelledCount = cancelledOrderIds.Count;

        var counts = current.ToDictionary(x => x.Status, x => x.Count);
        int Count(OrderStatus status) => counts.TryGetValue(status, out var value) ? value : 0;

        var pending = Count(OrderStatus.Pending) + Count(OrderStatus.Confirmed);
        var preparing = Count(OrderStatus.Preparing);
        var ready = Count(OrderStatus.Ready);
        var onTheWay = Count(OrderStatus.OutForDelivery);

        var readyOrders = await db.ORD_OrderStatusHistories.AsNoTracking()
            .Where(h => h.IsActive && h.ToStatus == OrderStatus.Ready &&
                        h.ChangedAt >= from && h.ChangedAt < toExclusive)
            .Select(h => h.OrderId)
            .Distinct()
            .CountAsync();

        var deliveredOrders = await db.ORD_OrderStatusHistories.AsNoTracking()
            .Where(h => h.IsActive &&
                        (h.ToStatus == OrderStatus.Delivered || h.ToStatus == OrderStatus.Completed) &&
                        h.ChangedAt >= from && h.ChangedAt < toExclusive)
            .Select(h => h.OrderId)
            .Distinct()
            .CountAsync();

        var statusTable = new AiTable
        {
            Title = "বর্তমান অর্ডার স্ট্যাটাস",
            Columns = new() { "স্ট্যাটাস", "অর্ডার" }
        };
        foreach (OrderStatus status in Enum.GetValues<OrderStatus>())
        {
            var count = Count(status);
            if (count == 0) continue;
            statusTable.Rows.Add(new List<string> { StatusLabel(status), AiText.Number(count) });
        }
        statusTable.Footer = "বর্তমান অবস্থা (সব সময়ের সক্রিয় অর্ডার)";

        var moveTable = new AiTable
        {
            Title = $"এই সময়ের পরিবর্তন — {rangeLabel}",
            Columns = new() { "নতুন স্ট্যাটাস", "সংখ্যা" }
        };
        foreach (var move in moves.OrderByDescending(m => m.Count))
            moveTable.Rows.Add(new List<string> { StatusLabel(move.Status), AiText.Number(move.Count) });
        if (moveTable.Rows.Count == 0)
            moveTable.Rows.Add(new List<string> { "কোনো পরিবর্তন নেই", "০" });
        moveTable.Footer = $"এই সময়ে নতুন অর্ডার {AiText.Number(placed)}টি · বাতিল {AiText.Number(cancelledCount)}টি";

        var typeTable = new AiTable
        {
            Title = "খোলা অর্ডার — কীভাবে দিতে হবে",
            Columns = new() { "ধরন", "অর্ডার" }
        };
        var openByType = openOrders.GroupBy(o => o.OrderType).ToDictionary(g => g.Key, g => g.Count());
        typeTable.Rows.Add(new List<string>
        {
            "ডাইন-ইন", AiText.Number(openByType.GetValueOrDefault(OrderType.DineIn))
        });
        typeTable.Rows.Add(new List<string>
        {
            "সেলফ পিকআপ / পার্সেল", AiText.Number(openByType.GetValueOrDefault(OrderType.Parcel))
        });
        typeTable.Rows.Add(new List<string>
        {
            "ডেলিভারি", AiText.Number(openByType.GetValueOrDefault(OrderType.Delivery))
        });
        typeTable.Footer = $"ডেলিভারির পথে {AiText.Number(onTheWay)}টি · রাইডার ছাড়া ডেলিভারি " +
                           AiText.Number(openOrders.Count(o => o.OrderType == OrderType.Delivery && !o.DeliveryManId.HasValue)) + "টি";

        var placedTypeTable = new AiTable
        {
            Title = $"এই সময়ের অর্ডার — ধরন অনুযায়ী",
            Columns = new() { "ধরন", "অর্ডার", "শেয়ার" }
        };
        var placedTotal = placedByType.Values.Sum();
        foreach (var type in new[] { OrderType.DineIn, OrderType.Parcel, OrderType.Delivery })
        {
            var count = placedByType.GetValueOrDefault(type);
            var share = placedTotal > 0 ? count * 100m / placedTotal : 0m;
            placedTypeTable.Rows.Add(new List<string>
            {
                TypeLabel(type), AiText.Number(count), AiText.Percent(share)
            });
        }
        placedTypeTable.Footer = $"এই সময়ে মোট {AiText.Number(placedTotal)}টি (বাতিল ছাড়া) — {rangeLabel}।";

        var headline =
            $"{rangeLabel}: বর্তমানে {AiText.Number(pending)}টি অর্ডার পেন্ডিং (খাবার তৈরি শুরু হয়নি), " +
            $"{AiText.Number(preparing)}টি প্রস্তুত হচ্ছে, {AiText.Number(ready)}টি রেডি, " +
            $"{AiText.Number(onTheWay)}টি ডেলিভারির পথে। " +
            $"এই সময়ে নতুন অর্ডার {AiText.Number(placed)}টি — ডাইন-ইন {AiText.Number(placedByType.GetValueOrDefault(OrderType.DineIn))}টি, " +
            $"সেলফ পিকআপ {AiText.Number(placedByType.GetValueOrDefault(OrderType.Parcel))}টি, " +
            $"ডেলিভারি {AiText.Number(placedByType.GetValueOrDefault(OrderType.Delivery))}টি। " +
            $"রেডি হয়েছে {AiText.Number(readyOrders)}টি, বাতিল {AiText.Number(cancelledCount)}টি ({AiText.Money(cancelAmount)}), " +
            $"ডেলিভারি সম্পন্ন {AiText.Number(deliveredOrders)}টি।";

        return new AiToolResult
        {
            Tool = "GetOrderStatusSummary",
            RangeLabel = rangeLabel,
            Headline = headline,
            Tables = new() { statusTable, typeTable, placedTypeTable, moveTable },
            RowCount = current.Sum(x => x.Count),
            DataJson = JsonSerializer.Serialize(new
            {
                period = rangeLabel,
                current = current.ToDictionary(x => x.Status.ToString(), x => x.Count),
                openOrders = openOrders.Count,
                openByType = openByType.ToDictionary(x => x.Key.ToString(), x => x.Value),
                placedInRange = placed,
                placedByType = placedByType.ToDictionary(x => x.Key.ToString(), x => x.Value),
                cancelledInRange = cancelledCount,
                cancelledAmount = cancelAmount,
                readyInRange = readyOrders,
                deliveredInRange = deliveredOrders,
                movements = moves.ToDictionary(x => x.Status.ToString(), x => x.Count)
            }, JsonOptions)
        };
    }

    // ── 3. Top selling items ────────────────────────────────────────────
    public async Task<AiToolResult> GetTopItemsAsync(DateTime from, DateTime toExclusive, string rangeLabel, int take = 5)
    {
        using var db = NewContext();

        var rows = await db.ORD_OrderItems.AsNoTracking()
            .Join(db.ORD_Orders.AsNoTracking(),
                i => i.OrderId, o => o.Id,
                (i, o) => new { Item = i, Order = o })
            .Where(x => x.Item.IsActive && x.Order.IsActive &&
                        x.Order.OrderStatus != OrderStatus.Cancelled &&
                        x.Order.RecordedOn >= from && x.Order.RecordedOn < toExclusive)
            .Select(x => new
            {
                x.Item.ProductId,
                x.Item.SetMenuId,
                x.Item.Quantity,
                x.Item.LineTotal,
                x.Item.OrderId
            })
            .ToListAsync();

        if (rows.Count == 0)
        {
            return new AiToolResult
            {
                Tool = "GetTopItems",
                RangeLabel = rangeLabel,
                Headline = $"{rangeLabel}: কোনো আইটেম বিক্রি হয়নি।",
                Tables = new()
                {
                    new AiTable
                    {
                        Title = "সবচেয়ে বেশি বিক্রি",
                        Columns = new() { "খাবার", "ইউনিট", "বিক্রি" },
                        Footer = "এই সময়ে কোনো অর্ডার আইটেম নেই।"
                    }
                },
                DataJson = JsonSerializer.Serialize(new { period = rangeLabel, items = Array.Empty<object>() }, JsonOptions)
            };
        }

        var names = await LoadItemNamesAsync(db);
        var grouped = rows
            .GroupBy(r => (r.ProductId, r.SetMenuId))
            .Select(g => new
            {
                Name = names.Resolve(g.Key.ProductId, g.Key.SetMenuId),
                Units = g.Sum(x => x.Quantity),
                Orders = g.Select(x => x.OrderId).Distinct().Count(),
                Revenue = g.Sum(x => x.LineTotal)
            })
            .OrderByDescending(x => x.Units)
            .ThenByDescending(x => x.Revenue)
            .Take(Math.Clamp(take, 1, 20))
            .ToList();

        var table = new AiTable
        {
            Title = $"সবচেয়ে বেশি বিক্রি — {rangeLabel}",
            Columns = new() { "খাবার", "ইউনিট", "অর্ডার", "বিক্রি" }
        };
        foreach (var item in grouped)
            table.Rows.Add(new List<string>
            {
                AiText.Trim(item.Name, 40), AiText.Number(item.Units),
                AiText.Number(item.Orders), AiText.Money(item.Revenue)
            });

        var units = grouped.Sum(x => x.Units);
        var revenue = grouped.Sum(x => x.Revenue);
        table.Footer = $"শীর্ষ {AiText.Number(grouped.Count)} আইটেম · {AiText.Number(units)} ইউনিট · {AiText.Money(revenue)}";
        var topNames = string.Join(", ", grouped.Take(3).Select(x => x.Name));
        var headline = $"{rangeLabel}: সবচেয়ে বেশি বিক্রি {topNames}। " +
                       $"শীর্ষ {AiText.Number(grouped.Count)}টি আইটেমে {AiText.Number(units)} ইউনিট, {AiText.Money(revenue)}।";

        return new AiToolResult
        {
            Tool = "GetTopItems",
            RangeLabel = rangeLabel,
            Headline = headline,
            Tables = new() { table },
            RowCount = grouped.Count,
            DataJson = JsonSerializer.Serialize(new
            {
                period = rangeLabel,
                items = grouped.Select(x => new { name = x.Name, units = x.Units, orders = x.Orders, revenue = x.Revenue })
            }, JsonOptions)
        };
    }

    // ── 3b. Sales for one named item / category ─────────────────────────
    public async Task<AiToolResult> GetItemSalesAsync(DateTime from, DateTime toExclusive, string rangeLabel, string search)
    {
        using var db = NewContext();
        var match = await MatchCatalogAsync(db, search);

        if (!match.Found)
        {
            return new AiToolResult
            {
                Tool = "GetItemSales",
                RangeLabel = rangeLabel,
                Headline = $"«{AiText.Trim(search, 50)}» নামে কোনো খাবার বা ক্যাটাগরি পাওয়া যায়নি। নামটা একটু অন্যভাবে লিখুন।",
                Tables = new(),
                NotFound = true,
                Note = "ক্যাটালগে না থাকা নামের জন্য কোনো সংখ্যা বানানো হয় না।",
                DataJson = JsonSerializer.Serialize(new { period = rangeLabel, product = search, note = "catalog match not found" }, JsonOptions)
            };
        }

        var productIds = match.ProductIds;
        var setMenuIds = match.SetMenuIds;

        var rows = await db.ORD_OrderItems.AsNoTracking()
            .Join(db.ORD_Orders.AsNoTracking(),
                i => i.OrderId, o => o.Id,
                (i, o) => new { Item = i, Order = o })
            .Where(x => x.Item.IsActive && x.Order.IsActive &&
                        x.Order.OrderStatus != OrderStatus.Cancelled &&
                        x.Order.RecordedOn >= from && x.Order.RecordedOn < toExclusive &&
                        ((x.Item.ProductId.HasValue && productIds.Contains(x.Item.ProductId.Value)) ||
                         (x.Item.SetMenuId.HasValue && setMenuIds.Contains(x.Item.SetMenuId.Value))))
            .Select(x => new
            {
                x.Item.ProductId,
                x.Item.SetMenuId,
                x.Item.Quantity,
                x.Item.LineTotal,
                x.Item.OrderId,
                x.Item.SelectedSizeId
            })
            .ToListAsync();

        var names = await LoadItemNamesAsync(db);
        var table = new AiTable
        {
            Title = $"«{AiText.Trim(match.Label, 45)}» — বিক্রির হিসাব",
            Columns = new() { "খাবার", "ইউনিট", "অর্ডার", "বিক্রি" }
        };

        if (rows.Count == 0)
        {
            table.Footer = "এই সময়ে কোনো বিক্রি হয়নি।";
            return new AiToolResult
            {
                Tool = "GetItemSales",
                RangeLabel = rangeLabel,
                Headline = $"{rangeLabel}: «{match.Label}»-এর কোনো বিক্রি পাওয়া যায়নি।",
                Tables = new() { table },
                DataJson = JsonSerializer.Serialize(new
                {
                    period = rangeLabel, product = match.Label, unitsSold = 0, orders = 0, revenue = 0m
                }, JsonOptions)
            };
        }

        var grouped = rows
            .GroupBy(r => (r.ProductId, r.SetMenuId))
            .Select(g => new
            {
                Name = names.Resolve(g.Key.ProductId, g.Key.SetMenuId),
                Units = g.Sum(x => x.Quantity),
                Orders = g.Select(x => x.OrderId).Distinct().Count(),
                Revenue = g.Sum(x => x.LineTotal)
            })
            .OrderByDescending(x => x.Units)
            .ThenByDescending(x => x.Revenue)
            .ToList();

        foreach (var item in grouped)
            table.Rows.Add(new List<string>
            {
                AiText.Trim(item.Name, 45), AiText.Number(item.Units),
                AiText.Number(item.Orders), AiText.Money(item.Revenue)
            });

        var units = grouped.Sum(x => x.Units);
        var orders = rows.Select(x => x.OrderId).Distinct().Count();
        var revenue = grouped.Sum(x => x.Revenue);
        table.Footer = $"মোট {AiText.Number(orders)}টি অর্ডারে {AiText.Number(units)} ইউনিট · {AiText.Money(revenue)}";

        var headline =
            $"{rangeLabel}: «{match.Label}» মোট {AiText.Number(units)} ইউনিট বিক্রি হয়েছে, " +
            $"{AiText.Number(orders)}টি অর্ডারে বিক্রয়মূল্য {AiText.Money(revenue)}।";

        return new AiToolResult
        {
            Tool = "GetItemSales",
            RangeLabel = rangeLabel,
            Headline = headline,
            Tables = new() { table },
            RowCount = grouped.Count,
            DataJson = JsonSerializer.Serialize(new
            {
                period = rangeLabel,
                product = match.Label,
                unitsSold = units,
                orders,
                revenue,
                items = grouped.Select(x => new { name = x.Name, units = x.Units, orders = x.Orders, revenue = x.Revenue })
            }, JsonOptions)
        };
    }

    // ── 4. Payment mix ──────────────────────────────────────────────────
    public async Task<AiToolResult> GetPaymentMixAsync(DateTime from, DateTime toExclusive, string rangeLabel)
    {
        using var db = NewContext();

        var orders = await db.ORD_Orders.AsNoTracking()
            .Where(o => o.IsActive && o.OrderStatus != OrderStatus.Cancelled &&
                        o.RecordedOn >= from && o.RecordedOn < toExclusive)
            .Select(o => new { o.Id, o.TotalAmount, o.PaymentStatus })
            .ToListAsync();

        var orderIds = orders.Select(o => o.Id).ToList();

        var payments = orderIds.Count == 0
            ? new List<(PaymentMethod Method, decimal Amount)>()
            : (await db.PAY_Payments.AsNoTracking()
                .Where(p => p.IsActive && p.Status == "Completed" && orderIds.Contains(p.OrderId))
                .Select(p => new { p.PaymentMethod, p.Amount })
                .ToListAsync())
              .Select(p => (Method: p.PaymentMethod, Amount: p.Amount))
              .ToList();

        var byMethod = payments
            .GroupBy(p => p.Method)
            .Select(g => new { Method = g.Key, Amount = g.Sum(x => x.Amount), Count = g.Count() })
            .OrderByDescending(x => x.Amount)
            .ToList();

        var collected = byMethod.Sum(x => x.Amount);
        var sales = orders.Sum(o => o.TotalAmount);
        var unpaid = orders.Where(o => o.PaymentStatus != PaymentStatus.Paid).ToList();

        var methodTable = new AiTable
        {
            Title = "পেমেন্ট মেথড অনুযায়ী আদায়",
            Columns = new() { "মেথড", "লেনদেন", "টাকা", "শেয়ার" }
        };
        foreach (var row in byMethod)
        {
            var share = collected > 0m ? row.Amount / collected * 100m : 0m;
            methodTable.Rows.Add(new List<string>
            {
                PaymentLabel(row.Method), AiText.Number(row.Count), AiText.Money(row.Amount), AiText.Percent(share)
            });
        }
        methodTable.Footer = $"মোট আদায় {AiText.Money(collected)} · বিক্রি {AiText.Money(sales)}";

        var statusTable = new AiTable
        {
            Title = "অর্ডারের পেমেন্ট অবস্থা",
            Columns = new() { "অবস্থা", "অর্ডার", "টাকা" }
        };
        foreach (var group in orders.GroupBy(o => o.PaymentStatus))
            statusTable.Rows.Add(new List<string>
            {
                PaymentStatusLabel(group.Key), AiText.Number(group.Count()), AiText.Money(group.Sum(x => x.TotalAmount))
            });
        statusTable.Footer = $"বাকি/আংশিক {AiText.Number(unpaid.Count)}টি অর্ডার · {AiText.Money(unpaid.Sum(o => o.TotalAmount))}";

        var top = byMethod.FirstOrDefault();
        var headline =
            $"{rangeLabel}: মোট আদায় {AiText.Money(collected)}। " +
            (top is null
                ? "কোনো সম্পন্ন পেমেন্ট পাওয়া যায়নি।"
                : $"সবচেয়ে বেশি {PaymentLabel(top.Method)} — {AiText.Money(top.Amount)} ({AiText.Number(top.Count)}টি লেনদেন)। ") +
            $"বাকি/আংশিক {AiText.Number(unpaid.Count)}টি অর্ডার।";

        return new AiToolResult
        {
            Tool = "GetPaymentMix",
            RangeLabel = rangeLabel,
            Headline = headline,
            Tables = new() { methodTable, statusTable },
            RowCount = byMethod.Count,
            DataJson = JsonSerializer.Serialize(new
            {
                period = rangeLabel,
                sales,
                collected,
                unpaidOrders = unpaid.Count,
                unpaidAmount = unpaid.Sum(o => o.TotalAmount),
                methods = byMethod.Select(x => new { method = x.Method.ToString(), amount = x.Amount, count = x.Count })
            }, JsonOptions)
        };
    }

    // ── 5. Purchases & expenses ─────────────────────────────────────────
    public async Task<AiToolResult> GetExpenseSummaryAsync(DateTime from, DateTime toExclusive, string rangeLabel)
    {
        using var db = NewContext();

        var rows = await db.ACC_Expenses.AsNoTracking()
            .Where(e => e.IsActive && e.ExpenseDate >= from && e.ExpenseDate < toExclusive)
            .Select(e => new
            {
                e.Kind, e.ExpenseDate, e.Category, e.ItemName, e.Quantity, e.Unit,
                e.Amount, e.Vendor
            })
            .ToListAsync();

        var today = DateTime.Today;
        var todayPurchase = await db.ACC_Expenses.AsNoTracking()
            .Where(e => e.IsActive && e.Kind == ExpenseKind.Purchase &&
                        e.ExpenseDate >= today && e.ExpenseDate < today.AddDays(1))
            .SumAsync(e => (decimal?)e.Amount) ?? 0m;

        var totals = rows.GroupBy(r => r.Kind).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        var total = rows.Sum(r => r.Amount);
        var purchase = totals.GetValueOrDefault(ExpenseKind.Purchase);
        var daily = totals.GetValueOrDefault(ExpenseKind.Daily);
        var monthly = totals.GetValueOrDefault(ExpenseKind.Monthly);

        var kindTable = new AiTable
        {
            Title = $"খরচের ধরন — {rangeLabel}",
            Columns = new() { "ধরন", "এন্ট্রি", "টাকা" }
        };
        foreach (var kind in new[] { ExpenseKind.Purchase, ExpenseKind.Daily, ExpenseKind.Monthly })
        {
            var list = rows.Where(r => r.Kind == kind).ToList();
            kindTable.Rows.Add(new List<string>
            {
                ExpenseKindLabel(kind), AiText.Number(list.Count), AiText.Money(list.Sum(x => x.Amount))
            });
        }
        kindTable.Footer = $"মোট খরচ {AiText.Money(total)} · আজকের বাজার {AiText.Money(todayPurchase)}";

        var itemTable = new AiTable
        {
            Title = "কী কেনা হয়েছে (শীর্ষ ৮)",
            Columns = new() { "আইটেম", "পরিমাণ", "টাকা" }
        };
        var purchaseItems = rows
            .Where(r => r.Kind == ExpenseKind.Purchase)
            .GroupBy(r => string.IsNullOrWhiteSpace(r.ItemName) ? r.Category : r.ItemName)
            .Select(g => new
            {
                Name = g.Key,
                Quantity = string.Join(", ", g
                    .Where(x => x.Quantity.HasValue)
                    .Select(x => $"{x.Quantity:0.##} {x.Unit}".Trim())
                    .Where(x => x.Length > 0)
                    .Distinct()),
                Amount = g.Sum(x => x.Amount)
            })
            .OrderByDescending(x => x.Amount)
            .Take(8)
            .ToList();

        foreach (var item in purchaseItems)
            itemTable.Rows.Add(new List<string>
            {
                AiText.Trim(item.Name, 45),
                string.IsNullOrWhiteSpace(item.Quantity) ? "—" : AiText.Trim(item.Quantity, 30),
                AiText.Money(item.Amount)
            });
        if (itemTable.Rows.Count == 0)
            itemTable.Rows.Add(new List<string> { "এই সময়ে বাজার হয়নি", "—", "৳০" });
        itemTable.Footer = $"বাজার {AiText.Money(purchase)} · দৈনিক {AiText.Money(daily)} · মাসিক {AiText.Money(monthly)}";

        var headline =
            $"{rangeLabel}: মোট খরচ {AiText.Money(total)} — বাজার/কেনাকাটা {AiText.Money(purchase)}, " +
            $"দৈনিক {AiText.Money(daily)}, মাসিক বিল {AiText.Money(monthly)}। " +
            $"আজকের বাজার {AiText.Money(todayPurchase)}।";

        return new AiToolResult
        {
            Tool = "GetExpenseSummary",
            RangeLabel = rangeLabel,
            Headline = headline,
            Tables = new() { kindTable, itemTable },
            RowCount = rows.Count,
            DataJson = JsonSerializer.Serialize(new
            {
                period = rangeLabel,
                total,
                purchase,
                daily,
                monthly,
                todayPurchase,
                entries = rows.Count
            }, JsonOptions)
        };
    }

    // ── 6. Profit ───────────────────────────────────────────────────────
    public async Task<AiToolResult> GetProfitAsync(DateTime from, DateTime toExclusive, string rangeLabel)
    {
        using var db = NewContext();

        var sales = await db.ORD_Orders.AsNoTracking()
            .Where(o => o.IsActive && o.OrderStatus != OrderStatus.Cancelled &&
                        o.RecordedOn >= from && o.RecordedOn < toExclusive)
            .SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;

        var expenses = await db.ACC_Expenses.AsNoTracking()
            .Where(e => e.IsActive && e.ExpenseDate >= from && e.ExpenseDate < toExclusive)
            .GroupBy(e => e.Kind)
            .Select(g => new { Kind = g.Key, Amount = g.Sum(x => x.Amount) })
            .ToListAsync();

        var purchase = expenses.Where(e => e.Kind == ExpenseKind.Purchase).Sum(e => e.Amount);
        var daily = expenses.Where(e => e.Kind == ExpenseKind.Daily).Sum(e => e.Amount);
        var monthly = expenses.Where(e => e.Kind == ExpenseKind.Monthly).Sum(e => e.Amount);
        var totalExpense = purchase + daily + monthly;
        var profit = sales - totalExpense;
        var margin = sales > 0m ? profit / sales * 100m : 0m;

        var table = new AiTable
        {
            Title = $"লাভ-ক্ষতি — {rangeLabel}",
            Columns = new() { "খাত", "টাকা" }
        };
        table.Rows.Add(new List<string> { "বিক্রি", AiText.Money(sales) });
        table.Rows.Add(new List<string> { "− বাজার/কেনাকাটা", AiText.Money(purchase) });
        table.Rows.Add(new List<string> { "− দৈনিক খরচ", AiText.Money(daily) });
        table.Rows.Add(new List<string> { "− মাসিক বিল", AiText.Money(monthly) });
        table.Rows.Add(new List<string> { "= নিট লাভ", AiText.Money(profit) });
        table.Rows.Add(new List<string> { "মার্জিন", AiText.Percent(margin) });
        table.Footer = "বিক্রি = বাতিল ছাড়া অর্ডারের মোট টাকা।";

        var headline = profit >= 0m
            ? $"{rangeLabel}: বিক্রি {AiText.Money(sales)}, খরচ {AiText.Money(totalExpense)}, নিট লাভ {AiText.Money(profit)} (মার্জিন {AiText.Percent(margin)})।"
            : $"{rangeLabel}: বিক্রি {AiText.Money(sales)}, খরচ {AiText.Money(totalExpense)}, ফলে {AiText.Money(Math.Abs(profit))} ক্ষতি (মার্জিন {AiText.Percent(margin)})।";

        return new AiToolResult
        {
            Tool = "GetProfit",
            RangeLabel = rangeLabel,
            Headline = headline,
            Tables = new() { table },
            RowCount = 1,
            DataJson = JsonSerializer.Serialize(new
            {
                period = rangeLabel, sales, purchase, daily, monthly, totalExpense, profit, margin
            }, JsonOptions)
        };
    }

    // ── 7. Tables ───────────────────────────────────────────────────────
    public async Task<AiToolResult> GetTableStatusAsync()
    {
        using var db = NewContext();

        var tables = await db.ORD_Tables.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.TableNo)
            .Select(t => new { t.Id, t.TableNo, t.Capacity, t.IsOccupied })
            .ToListAsync();

        var openStatuses = new[]
        {
            OrderStatus.Pending, OrderStatus.Confirmed, OrderStatus.Preparing,
            OrderStatus.Ready, OrderStatus.OutForDelivery
        };

        var liveOrders = await db.ORD_Orders.AsNoTracking()
            .Where(o => o.IsActive && o.TableId.HasValue && openStatuses.Contains(o.OrderStatus))
            .Select(o => new { o.Id, o.TableId, o.OrderNumber, o.OrderStatus, o.TotalAmount })
            .ToListAsync();

        var busyTableIds = tables.Where(t => t.IsOccupied).Select(t => t.Id)
            .Concat(liveOrders.Where(o => o.TableId.HasValue).Select(o => o.TableId!.Value))
            .ToHashSet();
        var occupied = tables.Count(t => busyTableIds.Contains(t.Id));
        var free = tables.Count - occupied;

        var headTable = new AiTable
        {
            Title = "টেবিলের বর্তমান অবস্থা",
            Columns = new() { "অবস্থা", "টেবিল" }
        };
        headTable.Rows.Add(new List<string> { "ব্যস্ত (occupied)", AiText.Number(occupied) });
        headTable.Rows.Add(new List<string> { "খালি (free)", AiText.Number(free) });
        headTable.Rows.Add(new List<string> { "মোট টেবিল", AiText.Number(tables.Count) });
        headTable.Footer = $"মোট আসন {AiText.Number(tables.Sum(t => t.Capacity))}";

        var listTable = new AiTable
        {
            Title = "চলমান ডাইন-ইন অর্ডার",
            Columns = new() { "টেবিল", "অর্ডার", "স্ট্যাটাস", "টাকা" }
        };
        foreach (var order in liveOrders.OrderBy(o => o.TableId))
        {
            var table = tables.FirstOrDefault(t => t.Id == order.TableId);
            listTable.Rows.Add(new List<string>
            {
                table is null ? "—" : $"T-{table.TableNo}",
                order.OrderNumber,
                StatusLabel(order.OrderStatus),
                AiText.Money(order.TotalAmount)
            });
        }
        if (listTable.Rows.Count == 0)
            listTable.Rows.Add(new List<string> { "—", "কোনো চলমান অর্ডার নেই", "—", "—" });
        listTable.Footer = $"খালি টেবিল {AiText.Number(free)}টি · ব্যস্ত {AiText.Number(occupied)}টি";

        var headline =
            $"বর্তমানে {AiText.Number(occupied)}টি টেবিল ব্যস্ত, {AiText.Number(free)}টি খালি (মোট {AiText.Number(tables.Count)}টি)। " +
            $"চলমান ডাইন-ইন অর্ডার {AiText.Number(liveOrders.Count)}টি।";

        return new AiToolResult
        {
            Tool = "GetTableStatus",
            RangeLabel = "এখন",
            Headline = headline,
            Tables = new() { headTable, listTable },
            RowCount = tables.Count,
            DataJson = JsonSerializer.Serialize(new
            {
                total = tables.Count, occupied, free, liveOrders = liveOrders.Count
            }, JsonOptions)
        };
    }

    // ── 8. Customers: repeat & cancellation ─────────────────────────────
    public async Task<AiToolResult> GetCustomerInsightsAsync(DateTime from, DateTime toExclusive, string rangeLabel)
    {
        using var db = NewContext();

        // Staff accounts are never "customers"; POS orders they create count as walk-in.
        var staffUserIds = await (from ur in db.UserRoles.AsNoTracking()
                                  join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                  where r.Name != AppConstants.Customer
                                  select ur.UserId)
            .Distinct()
            .ToListAsync();
        var staffSet = staffUserIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        string? Clean(string? id) =>
            string.IsNullOrWhiteSpace(id) || staffSet.Contains(id) ? null : id;

        var validRaw = await db.ORD_Orders.AsNoTracking()
            .Where(o => o.IsActive && o.OrderStatus != OrderStatus.Cancelled &&
                        o.RecordedOn >= from && o.RecordedOn < toExclusive)
            .Select(o => new { o.Id, o.CustomerId, o.TotalAmount })
            .ToListAsync();
        var valid = validRaw
            .Select(o => new { o.Id, CustomerId = Clean(o.CustomerId), o.TotalAmount })
            .ToList();

        var cancelledIds = await db.ORD_OrderStatusHistories.AsNoTracking()
            .Where(h => h.IsActive && h.ToStatus == OrderStatus.Cancelled &&
                        h.ChangedAt >= from && h.ChangedAt < toExclusive)
            .Select(h => h.OrderId)
            .Distinct()
            .ToListAsync();

        var cancelledRaw = cancelledIds.Count == 0
            ? new List<(int Id, string? CustomerId, decimal TotalAmount)>()
            : (await db.ORD_Orders.AsNoTracking()
                .Where(o => cancelledIds.Contains(o.Id))
                .Select(o => new { o.Id, o.CustomerId, o.TotalAmount })
                .ToListAsync())
              .Select(o => (o.Id, o.CustomerId, o.TotalAmount))
              .ToList();
        var cancelled = cancelledRaw
            .Select(o => (o.Id, CustomerId: Clean(o.CustomerId), o.TotalAmount))
            .ToList();

        var customerIds = valid.Select(o => o.CustomerId)
            .Concat(cancelled.Select(o => o.CustomerId))
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .Distinct()
            .ToList();

        var users = customerIds.Count == 0
            ? new Dictionary<string, string>()
            : await db.Users.AsNoTracking()
                .Where(u => customerIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName, u.UserName })
                .ToDictionaryAsync(u => u.Id, u => DisplayName(u.FullName, u.UserName));

        var cancelledByCustomer = cancelled
            .Where(o => !string.IsNullOrWhiteSpace(o.CustomerId))
            .GroupBy(o => o.CustomerId!)
            .ToDictionary(g => g.Key, g => g.Count());

        var rows = valid
            .GroupBy(o => string.IsNullOrWhiteSpace(o.CustomerId) ? "" : o.CustomerId!)
            .Select(g => new
            {
                Key = g.Key,
                Name = string.IsNullOrWhiteSpace(g.Key)
                    ? "গেস্ট / ওয়াক-ইন"
                    : users.GetValueOrDefault(g.Key) ?? "কাস্টমার",
                Orders = g.Select(x => x.Id).Distinct().Count(),
                Sales = g.Sum(x => x.TotalAmount),
                Cancelled = string.IsNullOrWhiteSpace(g.Key) ? 0 : cancelledByCustomer.GetValueOrDefault(g.Key)
            })
            .OrderByDescending(x => x.Orders)
            .ThenByDescending(x => x.Sales)
            .ToList();

        // Cancellations can exist for customers with no completed order in the range.
        foreach (var extra in cancelledByCustomer.Where(pair => rows.All(r => r.Key != pair.Key)))
        {
            rows.Add(new
            {
                Key = extra.Key,
                Name = users.GetValueOrDefault(extra.Key) ?? "কাস্টমার",
                Orders = 0,
                Sales = 0m,
                Cancelled = extra.Value
            });
        }

        var distinctCustomers = rows.Count(r => !string.IsNullOrWhiteSpace(r.Key));
        var repeat = rows.Count(r => !string.IsNullOrWhiteSpace(r.Key) && r.Orders >= 2);
        var top = rows.Where(r => !string.IsNullOrWhiteSpace(r.Key)).OrderByDescending(r => r.Orders).FirstOrDefault();
        var topCanceller = rows.Where(r => r.Cancelled > 0).OrderByDescending(r => r.Cancelled).FirstOrDefault();

        var table = new AiTable
        {
            Title = $"কাস্টমার বিশ্লেষণ — {rangeLabel}",
            Columns = new() { "কাস্টমার", "অর্ডার", "বিক্রি", "বাতিল" }
        };
        foreach (var row in rows.Take(8))
            table.Rows.Add(new List<string>
            {
                AiText.Trim(row.Name, 32), AiText.Number(row.Orders),
                AiText.Money(row.Sales), AiText.Number(row.Cancelled)
            });
        table.Footer = $"মোট {AiText.Number(distinctCustomers)} জন কাস্টমার · রিপিট {AiText.Number(repeat)} জন · গেস্ট অর্ডার " +
                       AiText.Number(valid.Count(o => string.IsNullOrWhiteSpace(o.CustomerId))) + "টি";

        var headline =
            $"{rangeLabel}: {AiText.Number(distinctCustomers)} জন কাস্টমারের অর্ডার, " +
            $"এর মধ্যে {AiText.Number(repeat)} জন রিপিট (২+ অর্ডার)। " +
            (top is null ? "" : $"সবচেয়ে বেশি অর্ডার {top.Name} — {AiText.Number(top.Orders)}টি। ") +
            (topCanceller is null ? "এই সময়ে কাস্টমার-সংশ্লিষ্ট বাতিল নেই।" : $"সবচেয়ে বেশি বাতিল {topCanceller.Name} — {AiText.Number(topCanceller.Cancelled)}টি।");

        return new AiToolResult
        {
            Tool = "GetCustomerInsights",
            RangeLabel = rangeLabel,
            Headline = headline,
            Tables = new() { table },
            RowCount = rows.Count,
            Note = "কাস্টমারের ফোন, ঠিকানা ও পেমেন্ট আইডি কখনো দেখানো হয় না। স্টাফ অ্যাকাউন্টে করা POS অর্ডার গেস্ট হিসেবে ধরা হয়।",
            DataJson = JsonSerializer.Serialize(new
            {
                period = rangeLabel,
                distinctCustomers,
                repeatCustomers = repeat,
                guestOrders = valid.Count(o => string.IsNullOrWhiteSpace(o.CustomerId)),
                cancellations = cancelled.Count,
                topCustomers = rows.Take(8).Select(r => new
                {
                    name = r.Name, orders = r.Orders, sales = r.Sales, cancelled = r.Cancelled
                })
            }, JsonOptions)
        };
    }

    // ── 9. Delivery area ────────────────────────────────────────────────
    public async Task<AiToolResult> GetDeliveryAreaAsync(DateTime from, DateTime toExclusive, string rangeLabel)
    {
        using var db = NewContext();

        var deliveries = await db.ORD_Orders.AsNoTracking()
            .Where(o => o.IsActive && o.OrderStatus != OrderStatus.Cancelled &&
                        o.OrderType == OrderType.Delivery &&
                        o.RecordedOn >= from && o.RecordedOn < toExclusive)
            .Select(o => new { o.DeliveryAddress, o.DeliveryLandmark, o.TotalAmount })
            .ToListAsync();

        var grouped = deliveries
            .Select(o => new
            {
                Area = NormalizeArea(o.DeliveryLandmark, o.DeliveryAddress),
                o.TotalAmount
            })
            .Where(x => x.Area.Length > 0)
            .GroupBy(x => x.Area)
            .Select(g => new
            {
                Area = g.Key,
                Orders = g.Count(),
                Sales = g.Sum(x => x.TotalAmount)
            })
            .OrderByDescending(x => x.Orders)
            .ThenByDescending(x => x.Sales)
            .ToList();

        var table = new AiTable
        {
            Title = $"ডেলিভারি এলাকা — {rangeLabel}",
            Columns = new() { "এলাকা", "অর্ডার", "বিক্রি" }
        };
        foreach (var row in grouped.Take(8))
            table.Rows.Add(new List<string>
            {
                AiText.Trim(row.Area, 32), AiText.Number(row.Orders), AiText.Money(row.Sales)
            });
        if (table.Rows.Count == 0)
            table.Rows.Add(new List<string> { "এই সময়ে কোনো ডেলিভারি অর্ডার নেই", "০", "৳০" });
        table.Footer = $"মোট ডেলিভারি {AiText.Number(deliveries.Count)}টি · এলাকা {AiText.Number(grouped.Count)}টি";

        var top = grouped.FirstOrDefault();
        var headline =
            $"{rangeLabel}: {AiText.Number(deliveries.Count)}টি ডেলিভারি অর্ডার, {AiText.Number(grouped.Count)}টি এলাকায়। " +
            (top is null
                ? "এলাকাভিত্তিক তথ্য নেই।"
                : $"সবচেয়ে বেশি অর্ডার {top.Area} এলাকা থেকে — {AiText.Number(top.Orders)}টি, {AiText.Money(top.Sales)}।");

        return new AiToolResult
        {
            Tool = "GetDeliveryArea",
            RangeLabel = rangeLabel,
            Headline = headline,
            Tables = new() { table },
            RowCount = grouped.Count,
            Note = "এলাকা ঠিকানার শেষ অংশ/ল্যান্ডমার্ক থেকে ধরা হয়; সম্পূর্ণ ঠিকানা বা ফোন দেখানো হয় না।",
            DataJson = JsonSerializer.Serialize(new
            {
                period = rangeLabel,
                deliveries = deliveries.Count,
                areas = grouped.Select(x => new { area = x.Area, orders = x.Orders, sales = x.Sales })
            }, JsonOptions)
        };
    }

    // ── 10. Menu availability windows ───────────────────────────────────
    public async Task<AiToolResult> GetMenuAvailabilityAsync(string? search = null)
    {
        using var db = NewContext();

        var all = await LoadCatalogAsync(db);
        var scoped = string.IsNullOrWhiteSpace(search)
            ? all
            : MatchItems(all, search);

        if (!string.IsNullOrWhiteSpace(search) && scoped.Count == 0)
        {
            return new AiToolResult
            {
                Tool = "GetMenuAvailability",
                RangeLabel = "এখন",
                Headline = $"«{AiText.Trim(search, 50)}» নামে কোনো খাবার পাওয়া যায়নি।",
                Tables = new(),
                NotFound = true,
                DataJson = JsonSerializer.Serialize(new { product = search, note = "catalog match not found" }, JsonOptions)
            };
        }

        var now = DateTime.Now.TimeOfDay;
        var rows = scoped
            .Select(item => new
            {
                Item = item,
                AvailableNow = MNU_Availability.IsAvailableAt(item.From, item.To, now)
            })
            .OrderByDescending(x => x.AvailableNow)
            .ThenBy(x => x.Item.Name)
            .ToList();

        var availableNow = rows.Count(x => x.AvailableNow);
        var windowed = scoped.Count(i => i.From.HasValue || i.To.HasValue);
        var shown = rows.Take(25).ToList();

        var table = new AiTable
        {
            Title = string.IsNullOrWhiteSpace(search) ? "এখন কোন খাবার পাওয়া যায়" : $"«{AiText.Trim(search, 40)}» — উপলব্ধতা",
            Columns = new() { "খাবার", "ক্যাটাগরি", "সময়", "এখন" }
        };
        foreach (var row in shown)
            table.Rows.Add(new List<string>
            {
                AiText.Trim(row.Item.Name, 35),
                AiText.Trim(row.Item.Category, 20),
                MNU_Availability.DescribeWindow(row.Item.From, row.Item.To) == "All day"
                    ? "সারাদিন"
                    : MNU_Availability.DescribeWindow(row.Item.From, row.Item.To),
                row.AvailableNow ? "পাওয়া যাচ্ছে" : "এখন বন্ধ"
            });
        table.Footer = $"সক্রিয় {AiText.Number(scoped.Count)}টি · এখন পাওয়া যাচ্ছে {AiText.Number(availableNow)}টি · " +
                       $"সময়সীমা আছে {AiText.Number(windowed)}টির";

        var headline =
            $"এখন {AiText.Number(availableNow)}টি খাবার পাওয়া যাচ্ছে" +
            (string.IsNullOrWhiteSpace(search) ? $" (সক্রিয় মোট {AiText.Number(scoped.Count)}টির মধ্যে)" : $" — «{search}»-এর মধ্যে") +
            $"। {AiText.Number(windowed)}টি খাবারের নির্দিষ্ট সার্ভিং সময় আছে।";

        return new AiToolResult
        {
            Tool = "GetMenuAvailability",
            RangeLabel = "এখন",
            Headline = headline,
            Tables = new() { table },
            RowCount = scoped.Count,
            Note = "ইনগ্রেডিয়েন্ট স্টক লেজার নেই, তাই 'স্টক কত' নয় — মেনুতে সক্রিয়তা ও সার্ভিং সময় দেখানো হয়।",
            DataJson = JsonSerializer.Serialize(new
            {
                active = scoped.Count,
                availableNow,
                withWindow = windowed,
                items = shown.Select(x => new
                {
                    name = x.Item.Name,
                    category = x.Item.Category,
                    window = MNU_Availability.DescribeWindow(x.Item.From, x.Item.To),
                    availableNow = x.AvailableNow
                })
            }, JsonOptions)
        };
    }

    // ── Catalogue matching ──────────────────────────────────────────────

    private sealed record CatalogItem(int Id, string Name, string Category,
        TimeSpan? From, TimeSpan? To, bool IsSetMenu);

    private sealed class CatalogMatch
    {
        public bool Found { get; init; }
        public string Label { get; init; } = string.Empty;
        public List<int> ProductIds { get; init; } = new();
        public List<int> SetMenuIds { get; init; } = new();
    }

    private async Task<CatalogMatch> MatchCatalogAsync(RestaurantDbConModel db, string search)
    {
        var all = await LoadCatalogAsync(db);
        var matches = MatchItems(all, search, take: 8);

        if (matches.Count == 0)
            return new CatalogMatch { Found = false, Label = search };

        return new CatalogMatch
        {
            Found = true,
            Label = matches.Count == 1
                ? matches[0].Name
                : ResolvedGroupLabel(matches, search),
            ProductIds = matches.Where(m => !m.IsSetMenu).Select(m => m.Id).ToList(),
            SetMenuIds = matches.Where(m => m.IsSetMenu).Select(m => m.Id).ToList()
        };
    }

    /// <summary>Multiple matches: use the shared category name, else a title-cased search term.</summary>
    private static string ResolvedGroupLabel(List<CatalogItem> matches, string search)
    {
        var categories = matches
            .Select(m => m.Category?.Trim() ?? string.Empty)
            .Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return categories.Count == 1 ? categories[0] : TitleCase(search.Trim());
    }

    private async Task<List<CatalogItem>> LoadCatalogAsync(RestaurantDbConModel db)
    {
        var products = await (from p in db.MNU_Products.AsNoTracking()
                              join c in db.MNU_Categories.AsNoTracking() on p.CategoryId equals c.Id into cats
                              from c in cats.DefaultIfEmpty()
                              where p.IsActive
                              select new CatalogItem(p.Id, p.Name,
                                  c != null ? c.Name : string.Empty,
                                  p.AvailableFrom, p.AvailableTo, false))
            .ToListAsync();

        var setMenus = await db.MNU_SetMenus.AsNoTracking()
            .Where(s => s.IsActive)
            .Select(s => new CatalogItem(s.Id, s.Name, "সেট মেনু", null, null, true))
            .ToListAsync();

        return products.Concat(setMenus).ToList();
    }

    private static List<CatalogItem> MatchItems(List<CatalogItem> all, string search, int take = 12)
    {
        var query = NormalizeText(search);
        if (query.Length == 0) return all;

        var queryTokens = query.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => !GenericWords.Contains(t))
            .ToArray();
        if (queryTokens.Length == 0) return all;

        var scored = new List<(CatalogItem Item, double Score)>();
        foreach (var item in all)
        {
            var name = NormalizeText(item.Name);
            if (name.Length == 0) continue;

            if (query.Contains(name, StringComparison.Ordinal))
            {
                scored.Add((item, 1.0));
                continue;
            }

            var nameTokens = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var matched = 0.0;
            foreach (var nt in nameTokens)
            {
                var best = 0.0;
                foreach (var qt in queryTokens)
                {
                    if (qt == nt) { best = 1.0; break; }
                    if (nt.Length >= 5 && qt.Length >= 5)
                    {
                        var similarity = Similarity(qt, nt);
                        if (similarity >= 0.75) best = Math.Max(best, similarity);
                    }
                    else if (nt.Length >= 3 && qt.Length >= 3 &&
                             (nt.StartsWith(qt, StringComparison.Ordinal) || qt.StartsWith(nt, StringComparison.Ordinal)))
                    {
                        best = Math.Max(best, 0.65);
                    }
                }

                matched += best;
            }

            var score = matched / nameTokens.Length;
            if (score >= 0.6) scored.Add((item, score));
        }

        // A category name ("biryani", "drinks") selects every active dish in it.
        var categories = all
            .Select(i => NormalizeText(i.Category))
            .Where(c => c.Length >= 3 && queryTokens.Any(t => t.Length >= 3 && c.Contains(t, StringComparison.Ordinal)))
            .Distinct()
            .ToHashSet();

        if (categories.Count > 0)
        {
            foreach (var item in all.Where(i => categories.Contains(NormalizeText(i.Category))))
            {
                if (scored.All(s => s.Item.Id != item.Id || s.Item.IsSetMenu != item.IsSetMenu))
                    scored.Add((item, 0.7));
            }
        }

        return scored
            .OrderByDescending(s => s.Score)
            .ThenBy(s => s.Item.Name)
            .Select(s => s.Item)
            .Take(take)
            .ToList();
    }

    // ── Shared helpers ──────────────────────────────────────────────────

    private sealed class ItemNames
    {
        private readonly Dictionary<int, string> m_Products;
        private readonly Dictionary<int, string> m_SetMenus;

        public ItemNames(Dictionary<int, string> products, Dictionary<int, string> setMenus)
        {
            m_Products = products;
            m_SetMenus = setMenus;
        }

        public string Resolve(int? productId, int? setMenuId)
        {
            if (productId.HasValue && m_Products.TryGetValue(productId.Value, out var product))
                return product;
            if (setMenuId.HasValue && m_SetMenus.TryGetValue(setMenuId.Value, out var setMenu))
                return setMenu;
            return productId?.ToString() ?? setMenuId?.ToString() ?? "অজানা আইটেম";
        }
    }

    private static async Task<ItemNames> LoadItemNamesAsync(RestaurantDbConModel db)
    {
        var products = await db.MNU_Products.AsNoTracking()
            .ToDictionaryAsync(p => p.Id, p => p.Name);
        var setMenus = await db.MNU_SetMenus.AsNoTracking()
            .ToDictionaryAsync(s => s.Id, s => s.Name);
        return new ItemNames(products, setMenus);
    }

    private static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var folded = value.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        return Regex.Replace(folded, @"[^\p{L}\p{Nd}\p{M}]+", " ").Trim();
    }

    /// <summary>Optimal string alignment distance (Levenshtein + transposition).</summary>
    private static int Distance(string source, string target, int max)
    {
        if (source == target) return 0;
        var n = source.Length;
        var m = target.Length;
        if (n == 0) return m;
        if (m == 0) return n;
        if (Math.Abs(n - m) > max) return max + 1;

        var prev2 = new int[m + 1];
        var prev = new int[m + 1];
        var current = new int[m + 1];
        for (var j = 0; j <= m; j++) prev[j] = j;

        for (var i = 1; i <= n; i++)
        {
            current[0] = i;
            var rowMin = current[0];
            for (var j = 1; j <= m; j++)
            {
                var cost = source[i - 1] == target[j - 1] ? 0 : 1;
                var value = Math.Min(Math.Min(current[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                if (i > 1 && j > 1 && source[i - 1] == target[j - 2] && source[i - 2] == target[j - 1])
                    value = Math.Min(value, prev2[j - 2] + 1);
                current[j] = value;
                if (value < rowMin) rowMin = value;
            }

            if (rowMin > max) return max + 1;

            var recycle = prev2;
            prev2 = prev;
            prev = current;
            current = recycle;
        }

        return prev[m];
    }

    private static double Similarity(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a == b) return 1;
        var longest = Math.Max(a.Length, b.Length);
        var max = Math.Max(1, (int)Math.Ceiling(longest / 3.0));
        var distance = Distance(a, b, max);
        return distance > max ? 0 : 1.0 - (double)distance / longest;
    }

    private static string StatusLabel(OrderStatus status) => status switch
    {
        OrderStatus.Pending => "পেন্ডিং",
        OrderStatus.Confirmed => "কনফার্মড",
        OrderStatus.Preparing => "প্রস্তুত হচ্ছে",
        OrderStatus.Ready => "রেডি",
        OrderStatus.OutForDelivery => "ডেলিভারির পথে",
        OrderStatus.Delivered => "ডেলিভারড",
        OrderStatus.Completed => "সম্পন্ন",
        OrderStatus.Cancelled => "বাতিল",
        _ => status.ToString()
    };

    private static string TypeLabel(OrderType type) => type switch
    {
        OrderType.DineIn => "ডাইন-ইন",
        OrderType.Parcel => "সেলফ পিকআপ / পার্সেল",
        OrderType.Delivery => "ডেলিভারি",
        _ => type.ToString()
    };

    private static string PaymentLabel(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "ক্যাশ",
        PaymentMethod.Card => "কার্ড",
        PaymentMethod.Online => "অনলাইন",
        PaymentMethod.Split => "স্প্লিট",
        _ => method.ToString()
    };

    private static string PaymentStatusLabel(PaymentStatus status) => status switch
    {
        PaymentStatus.Unpaid => "বাকি",
        PaymentStatus.Partial => "আংশিক",
        PaymentStatus.Paid => "পরিশোধিত",
        PaymentStatus.Refunded => "ফেরত",
        _ => status.ToString()
    };

    private static string ExpenseKindLabel(ExpenseKind kind) => kind switch
    {
        ExpenseKind.Purchase => "বাজার / কেনাকাটা",
        ExpenseKind.Daily => "দৈনিক খরচ",
        ExpenseKind.Monthly => "মাসিক বিল",
        _ => kind.ToString()
    };

    private static string DisplayName(string? fullName, string? userName)
    {
        if (!string.IsNullOrWhiteSpace(fullName)) return fullName.Trim();
        if (string.IsNullOrWhiteSpace(userName)) return "কাস্টমার";
        var at = userName.IndexOf('@');
        return at > 0 ? userName[..at] : userName;
    }

    private static string NormalizeArea(string? landmark, string? address)
    {
        if (!string.IsNullOrWhiteSpace(landmark)) return TitleCase(landmark);
        if (string.IsNullOrWhiteSpace(address)) return string.Empty;

        var parts = address.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var area = parts.Length == 0 ? address.Trim() : parts[^1];
        return TitleCase(area);
    }

    private static string TitleCase(string value)
    {
        var text = value.Trim();
        if (text.Length == 0) return text;
        var builder = new StringBuilder(text.Length);
        var upper = true;
        foreach (var c in text)
        {
            builder.Append(upper ? char.ToUpperInvariant(c) : c);
            upper = c is ' ' or '-' or '/';
        }

        return builder.ToString();
    }
}
