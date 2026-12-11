namespace Restaurant.DataAccess.Ifaces.ADM;

/// <summary>
/// Fixed, aggregate-only, read-only analytics used by the admin AI assistant.
/// Every method only runs SELECT (COUNT/SUM/GROUP BY); no insert/update/delete exists here.
/// Date boundaries are local restaurant time (Bangladesh), with <c>to</c> exclusive.
/// </summary>
public interface IADMAiAnalytics
{
    Task<AiToolResult> GetSalesSummaryAsync(DateTime from, DateTime toExclusive, string rangeLabel);

    Task<AiToolResult> GetOrderStatusSummaryAsync(DateTime from, DateTime toExclusive, string rangeLabel);

    Task<AiToolResult> GetTopItemsAsync(DateTime from, DateTime toExclusive, string rangeLabel, int take = 5);

    Task<AiToolResult> GetItemSalesAsync(DateTime from, DateTime toExclusive, string rangeLabel, string search);

    Task<AiToolResult> GetPaymentMixAsync(DateTime from, DateTime toExclusive, string rangeLabel);

    Task<AiToolResult> GetExpenseSummaryAsync(DateTime from, DateTime toExclusive, string rangeLabel);

    Task<AiToolResult> GetProfitAsync(DateTime from, DateTime toExclusive, string rangeLabel);

    Task<AiToolResult> GetTableStatusAsync();

    Task<AiToolResult> GetCustomerInsightsAsync(DateTime from, DateTime toExclusive, string rangeLabel);

    Task<AiToolResult> GetDeliveryAreaAsync(DateTime from, DateTime toExclusive, string rangeLabel);

    Task<AiToolResult> GetMenuAvailabilityAsync(string? search = null);
}
