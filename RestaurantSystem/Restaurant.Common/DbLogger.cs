using System.Diagnostics;

namespace Restaurant.Common;

/// <summary>
/// Lightweight file logger. Web layer extends this to also persist critical errors to DB.
/// </summary>
public class DbLogger : IDbLogger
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

    public virtual void CriticalEntry(string? userName, string exception, string? requestPath = null) =>
        Write("CRITICAL", FormatCritical(userName, exception, requestPath));

    protected static string FormatCritical(string? userName, string exception, string? requestPath) =>
        $"User: {userName ?? "anonymous"}{Environment.NewLine}Path: {requestPath ?? "-"}{Environment.NewLine}{exception}";

    private void Write(string level, string message)
    {
        try
        {
            var file = Path.Combine(m_LogDirectory, $"rms-{DateTime.Now:yyyyMMdd}.log");
            var line = $"[{DateTime.Now:O}] [{level}] {message}{Environment.NewLine}";
            File.AppendAllText(file, line);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            // Logging must never bring down the request.
        }
    }
}
