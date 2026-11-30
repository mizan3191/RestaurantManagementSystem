namespace Restaurant.Common;

/// <summary>
/// Lightweight file logger following the Beraten IDbLogger convention.
/// Serilog is configured at the host level; this writer keeps the
/// m_Log.CriticalEntry(user, exception) call available in every page model.
/// </summary>
public sealed class DbLogger : IDbLogger
{
    private readonly string m_LogDirectory;

    public DbLogger(string? logDirectory = null)
    {
        m_LogDirectory = logDirectory ?? Path.Combine(AppContext.BaseDirectory, "logs");
        Directory.CreateDirectory(m_LogDirectory);
    }

    public void Info(string message) => Write("INFO", message);

    public void Warning(string message) => Write("WARN", message);

    public void Error(string message) => Write("ERROR", message);

    public void CriticalEntry(string? userName, string exception) =>
        Write("CRITICAL", $"User: {userName ?? "anonymous"}{Environment.NewLine}{exception}");

    private void Write(string level, string message)
    {
        try
        {
            var file = Path.Combine(m_LogDirectory, $"rms-{DateTime.Now:yyyyMMdd}.log");
            var line = $"{TimeZoneUtility.DateTimeNowString} [{level}] {message}{Environment.NewLine}";
            File.AppendAllText(file, line);
        }
        catch
        {
            // Logging must never break the request.
        }
    }
}
