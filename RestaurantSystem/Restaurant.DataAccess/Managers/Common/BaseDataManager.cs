using System.Data;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.Domain.ADM;

namespace Restaurant.DataAccess.Managers.Common;

/// <summary>
/// Base manager (NEVER EDIT). Shared EF/ADO.NET helpers used by every module manager,
/// following the Beraten BaseDataManager convention.
/// </summary>
public abstract class BaseDataManager
{
    private static readonly JsonSerializerOptions s_AuditJsonOptions = new()
    {
        ReferenceHandler = ReferenceHandler.IgnoreCycles
    };

    protected readonly RestaurantDbConModel dbModel;

    protected BaseDataManager(RestaurantDbConModel context)
    {
        dbModel = context;
    }

    #region Read helpers

    protected T? FindEntity<T>(int id) where T : class => dbModel.Set<T>().Find(id);

    protected T? GetEntityFirstRowData<T>(Expression<Func<T, bool>> predicate) where T : class =>
        dbModel.Set<T>().AsNoTracking().FirstOrDefault(predicate);

    protected IList<T> GetEntityListDataNoTracking<T>(Expression<Func<T, bool>> predicate) where T : class =>
        dbModel.Set<T>().AsNoTracking().Where(predicate).ToList();

    protected IList<T> GetAllEntitiesNoTracking<T>() where T : class =>
        dbModel.Set<T>().AsNoTracking().ToList();

    /// <summary>Runs a stored procedure (or any SQL) and maps its result columns to a DTO.</summary>
    protected IList<T> GetListData<T>(string sql) where T : new()
    {
        var result = new List<T>();
        var connection = dbModel.Database.GetDbConnection();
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

    protected T? GetScalarData<T>(string sql)
    {
        var connection = dbModel.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose) connection.Open();

        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.CommandType = CommandType.Text;
            var value = command.ExecuteScalar();
            if (value is null || value is DBNull) return default;
            var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            return (T)Convert.ChangeType(value, target, CultureInfo.InvariantCulture);
        }
        finally
        {
            if (shouldClose) connection.Close();
        }
    }

    #endregion Read helpers

    #region Write helpers

    protected int AddUpdateEntity<T>(T entity) where T : class
    {
        StampAudit(entity);
        dbModel.Set<T>().Add(entity);
        dbModel.SaveChanges();
        return GetId(entity);
    }

    protected bool UpdateAndArchiveEntity<T>(T entity, T? original) where T : class
    {
        if (original is not null && !ReferenceEquals(original, entity))
        {
            dbModel.Entry(original).State = EntityState.Detached;
            WriteAuditLog(typeof(T).Name, GetId(entity).ToString(CultureInfo.InvariantCulture),
                "Update",
                JsonSerializer.Serialize(original, s_AuditJsonOptions),
                JsonSerializer.Serialize(entity, s_AuditJsonOptions));
        }

        SetProperty(entity, "UpdatedOn", DateTime.Now);
        dbModel.Entry(entity).State = EntityState.Modified;
        dbModel.SaveChanges();
        return true;
    }

    protected void WriteAuditLog(string entityName, string entityId, string action,
        string? oldValues, string? newValues, string? userId = null)
    {
        dbModel.ADM_AuditLogs.Add(new ADM_AuditLog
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
        dbModel.SaveChanges();
    }

    protected string GetNextOrderNumber()
    {
        var prefix = "ORD-" + DateTime.Now.ToString("yyyyMMdd");
        var next = GetScalarData<int>($"EXEC GetNextOrderNumber @prefix='{prefix}'");
        return $"{prefix}-{next:D4}";
    }

    private static void StampAudit<T>(T entity)
    {
        SetProperty(entity, "RecordedOn", DateTime.Now);
        SetProperty(entity, "RecordedBy", "system");
    }

    private static void SetProperty<T>(T entity, string name, object value)
    {
        var property = entity!.GetType().GetProperty(name);
        if (property is null || !property.CanWrite) return;

        // Only fill empty audit fields; caller-supplied values always win.
        var current = property.GetValue(entity);
        var defaultValue = property.PropertyType.IsValueType
            ? Activator.CreateInstance(property.PropertyType)
            : null;
        if (!Equals(current, defaultValue)) return;

        property.SetValue(entity, value);
    }

    private static int GetId<T>(T entity)
    {
        var property = entity!.GetType().GetProperty("Id");
        return property?.GetValue(entity) is int id ? id : 0;
    }

    #endregion Write helpers
}
