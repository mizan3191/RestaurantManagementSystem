using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.ADM;
using Restaurant.DataAccess.Managers.Common;
using Restaurant.Domain.ADM;

namespace Restaurant.DataAccess.Managers.ADM;

public class ADMUserMenuManager : BaseDataManager, IADMUserMenu
{
    public ADMUserMenuManager(RestaurantDbConModel context) : base(context) { }

    public async Task<IList<ADM_UserMenuPermission>> GetByUserAsync(string userId)
    {
        try
        {
            return await dbModel.ADM_UserMenuPermissions
                .AsNoTracking()
                .Where(p => p.UserId == userId && p.IsActive)
                .ToListAsync();
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public async Task SaveAsync(string userId, IEnumerable<ADM_UserMenuPermission> permissions, string userName)
    {
        try
        {
            var incoming = permissions
                .Where(p => !string.IsNullOrWhiteSpace(p.MenuKey))
                .GroupBy(p => p.MenuKey)
                .ToDictionary(g => g.Key, g => g.Last().IsAllowed, StringComparer.OrdinalIgnoreCase);

            var existing = await dbModel.ADM_UserMenuPermissions
                .Where(p => p.UserId == userId)
                .ToListAsync();

            foreach (var pair in incoming)
            {
                var row = existing.FirstOrDefault(p =>
                    string.Equals(p.MenuKey, pair.Key, StringComparison.OrdinalIgnoreCase));
                if (row is null)
                {
                    dbModel.ADM_UserMenuPermissions.Add(new ADM_UserMenuPermission
                    {
                        UserId = userId,
                        MenuKey = pair.Key,
                        IsAllowed = pair.Value,
                        IsActive = true,
                        RecordedBy = userName,
                        RecordedOn = DateTime.Now
                    });
                }
                else
                {
                    row.IsAllowed = pair.Value;
                    row.IsActive = true;
                    row.RecordedBy = userName;
                    row.RecordedOn = DateTime.Now;
                }
            }

            // Menu definitions can be removed in a future release; retire stale rows.
            var stale = existing.Where(p => !incoming.ContainsKey(p.MenuKey)).ToList();
            foreach (var row in stale)
                row.IsActive = false;

            await dbModel.SaveChangesAsync();
            AddAudit("SaveMenuAccess", userId, null,
                string.Join(", ", incoming.Select(k => $"{k.Key}={k.Value}")), userName);
            await dbModel.SaveChangesAsync();
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public async Task ResetAsync(string userId, string userName)
    {
        try
        {
            var rows = await dbModel.ADM_UserMenuPermissions
                .Where(p => p.UserId == userId)
                .ToListAsync();

            if (rows.Count == 0)
                return;

            dbModel.ADM_UserMenuPermissions.RemoveRange(rows);
            await dbModel.SaveChangesAsync();
            AddAudit("ResetMenuAccess", userId,
                string.Join(", ", rows.Select(r => $"{r.MenuKey}={r.IsAllowed}")), null, userName);
            await dbModel.SaveChangesAsync();
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    private void AddAudit(string action, string entityId, string? oldValues, string? newValues, string userName)
    {
        dbModel.ADM_AuditLogs.Add(new ADM_AuditLog
        {
            EntityName = nameof(ADM_UserMenuPermission),
            EntityId = entityId,
            Action = action,
            OldValues = oldValues,
            NewValues = newValues,
            UserId = userName,
            Timestamp = DateTime.Now,
            RecordedOn = DateTime.Now,
            RecordedBy = userName
        });
    }
}
