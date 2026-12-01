namespace Restaurant.Common;

/// <summary>
/// Application logging contract. Kept in Common so every layer can log
/// without taking a dependency on a concrete logging package.
/// </summary>
public interface IDbLogger
{
    void Info(string message);
    void Warning(string message);
    void Error(string message);
    void CriticalEntry(string? userName, string exception, string? requestPath = null);
}
