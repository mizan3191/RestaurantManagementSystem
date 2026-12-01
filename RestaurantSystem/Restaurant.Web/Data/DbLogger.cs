using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Restaurant.DataAccess.DbModel;
using Restaurant.Domain.ADM;

namespace Restaurant.Web.Data;

/// <summary>
/// Web logger: writes to file (base) and also persists critical errors to ADM_ErrorLogs.
/// Uses a fresh DbContext for every write, so logging never shares (or poisons) the DbContext
/// of the request/page that failed.
/// </summary>
public sealed class DbLogger(
    IServiceScopeFactory scopeFactory,
    IHttpContextAccessor httpContextAccessor,
    NavigationManager navigation) : Restaurant.Common.DbLogger
{
    private readonly IServiceScopeFactory m_ScopeFactory = scopeFactory;
    private readonly IHttpContextAccessor m_Http = httpContextAccessor;
    private readonly NavigationManager m_Navigation = navigation;

    public override void CriticalEntry(string? userName, string exception, string? requestPath = null)
    {
        base.CriticalEntry(userName, exception, requestPath);

        try
        {
            var path = ResolvePath(requestPath);
            var (message, inner, stack) = ParseException(exception);

            using var scope = m_ScopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<RestaurantDbConModel>();
            db.ADM_ErrorLogs.Add(new ADM_ErrorLog
            {
                Message = Truncate(message, 2000) ?? "Unknown error",
                InnerException = Truncate(inner, 4000),
                StackTrace = Truncate(stack, 8000),
                RequestPath = Truncate(path, 500),
                UserName = Truncate(string.IsNullOrWhiteSpace(userName) ? "anonymous" : userName, 256),
                CreatedAt = DateTime.Now,
                IsActive = true,
                RecordedBy = string.IsNullOrWhiteSpace(userName) ? "anonymous" : userName,
                RecordedOn = DateTime.Now
            });
            db.SaveChanges();
        }
        catch
        {
            // Logging must never break page flow.
        }
    }

    /// <summary>
    /// Explicit path passed by a page wins. Otherwise derive it from the Blazor circuit,
    /// then from the HTTP request. No error log should ever have a blank RequestPath.
    /// </summary>
    private string ResolvePath(string? requestPath)
    {
        if (!string.IsNullOrWhiteSpace(requestPath))
            return requestPath;

        try
        {
            var relative = m_Navigation.ToBaseRelativePath(m_Navigation.Uri).Split('?', '#')[0].Trim('/');
            if (!string.IsNullOrEmpty(relative))
                return "/" + relative;
        }
        catch
        {
            // NavigationManager may be unavailable outside an active circuit.
        }

        return m_Http.HttpContext?.Request.Path.Value ?? "/";
    }

    private static (string Message, string? Inner, string? Stack) ParseException(string exception)
    {
        if (string.IsNullOrWhiteSpace(exception))
            return ("Unknown error", null, null);

        var lines = exception.Replace("\r\n", "\n").Split('\n');
        var message = lines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l)) ?? "Unknown error";
        var inner = lines.FirstOrDefault(l => l.Contains("InnerException", StringComparison.OrdinalIgnoreCase));
        return (message.Trim(), inner?.Trim(), exception);
    }

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? value : value.Length <= max ? value : value[..max];
}
