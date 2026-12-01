using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.Domain.ADM;

namespace Restaurant.DataAccess.Managers.Common;

public abstract class BaseDataManager
{
    private readonly IDbContextFactory<RestaurantDbConModel> _contextFactory;

    public BaseDataManager(IDbContextFactory<RestaurantDbConModel> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    /// <summary>
    /// Creates a fresh, short-lived DbContext for a single operation. Blazor Server keeps a
    /// scoped DbContext alive for the whole user circuit, so concurrent operations (rapid clicks,
    /// timers, Task.Run) would otherwise share one context and throw
    /// "A second operation was started on this context instance".
    /// </summary>
    protected RestaurantDbConModel NewContext() => _contextFactory.CreateDbContext();

    #region APIs

    protected T? FindEntity<T>(int primaryKey) where T : class
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.Set<T>().Find(primaryKey);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    protected T? GetEntityFirstRowData<T>(Expression<Func<T, bool>> predicate) where T : class
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.Set<T>().Where(predicate).FirstOrDefault();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    protected IList<T> GetEntityListData<T>(Expression<Func<T, bool>> predicate) where T : class
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.Set<T>().Where(predicate).ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    protected IList<T> GetEntityListData<T>() where T : class
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.Set<T>().ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    protected IList<T> GetAllEntitiesNoTracking<T>() where T : class
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.Set<T>().AsNoTracking().ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    protected IList<T> GetListData<T>(string sql) where T : new()
    {
        try
        {
            using var _dbContext = NewContext();
            var result = new List<T>();
            var connection = _dbContext.Database.GetDbConnection();
            var shouldClose = connection.State != ConnectionState.Open;
            if (shouldClose) connection.Open();

            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                command.CommandType = CommandType.Text;

                using var reader = command.ExecuteReader();
                var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(p => p.CanWrite).ToList();

                while (reader.Read())
                {
                    var item = new T();
                    for (var i = 0; i < reader.FieldCount; i++)
                    {
                        if (reader.IsDBNull(i)) continue;
                        var column = reader.GetName(i);
                        var property = properties.FirstOrDefault(p =>
                            string.Equals(p.Name, column, StringComparison.OrdinalIgnoreCase));
                        if (property is null) continue;

                        var value = reader.GetValue(i);
                        var target = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                        if (target.IsEnum)
                            property.SetValue(item, Enum.ToObject(target, value));
                        else if (target.IsInstanceOfType(value))
                            property.SetValue(item, value);
                        else
                            property.SetValue(item, Convert.ChangeType(value, target, CultureInfo.InvariantCulture));
                    }

                    result.Add(item);
                }
            }
            finally
            {
                if (shouldClose) connection.Close();
            }

            return result;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    protected bool AddUpdateEntity<T>(T entity, bool keepDettached = true) where T : class
    {
        try
        {
            using var _dbContext = NewContext();
            if (_dbContext.Entry<T>(entity).IsKeySet)
                _dbContext.Update<T>(entity);
            else
                _dbContext.Add<T>(entity);

            _dbContext.SaveChanges();

            if (keepDettached)
            {
                _dbContext.Entry<T>(entity).State = EntityState.Detached;
            }

            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    protected int AddEntity<T>(T entity, bool keepDettached = true) where T : class
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.Add<T>(entity);
            _dbContext.SaveChanges();
            var id = GetId(entity);
            if (keepDettached)
                _dbContext.Entry<T>(entity).State = EntityState.Detached;
            return id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    protected bool UpdateEntity<T>(T entity, bool keepDettached = true) where T : class
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.Update<T>(entity);
            _dbContext.SaveChanges();
            if (keepDettached)
                _dbContext.Entry<T>(entity).State = EntityState.Detached;
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    protected bool RemoveEntity<T>(int id) where T : class
    {
        try
        {
            using var _dbContext = NewContext();
            var entity = _dbContext.Set<T>().Find(id);
            if (entity == null) return false;
            _dbContext.Remove<T>(entity);
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion

    protected void WriteAuditLog(string entityName, string entityId, string action,
        string? oldValues, string? newValues, string? userId = null)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.ADM_AuditLogs.Add(new ADM_AuditLog
            {
                EntityName = entityName,
                EntityId = entityId,
                Action = action,
                OldValues = oldValues,
                NewValues = newValues,
                UserId = userId ?? "system",
                Timestamp = DateTime.Now,
                RecordedOn = DateTime.Now,
                RecordedBy = userId ?? "system"
            });
            _dbContext.SaveChanges();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    protected string GetNextOrderNumber()
    {
        using var _dbContext = NewContext();
        var prefix = "ORD-" + DateTime.Now.ToString("yyyyMMdd");
        var next = _dbContext.Database.SqlQueryRaw<int>("EXEC GetNextOrderNumber @prefix={0}", prefix)
            .AsEnumerable().FirstOrDefault();
        return $"{prefix}-{next:D4}";
    }

    private static int GetId<T>(T entity)
    {
        var property = entity!.GetType().GetProperty("Id");
        return property?.GetValue(entity) is int id ? id : 0;
    }
}