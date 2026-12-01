using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.ADM;
using Restaurant.DataAccess.Managers.Common;
using Restaurant.Domain.ADM;

namespace Restaurant.DataAccess.Managers.ADM;

public class ADMUserMenuManager : BaseDataManager, IADMUserMenu
{
    public ADMUserMenuManager(IDbContextFactory<RestaurantDbConModel> contextFactory) : base(contextFactory)
    {
    }

    public async Task<IList<ADM_UserMenuPermission>> GetByUserAsync(string userId)
    {
        try
        {
            using var _dbContext = NewContext();
            return await _dbContext.ADM_UserMenuPermissions
                .AsNoTracking()
                .Where(p => p.UserId == userId && p.IsActive)
                .ToListAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public async Task SaveAsync(string userId, IEnumerable<ADM_UserMenuPermission> permissions, string userName)
    {
        try
        {
            using var _dbContext = NewContext();
            var incoming = permissions
                .Where(p => !string.IsNullOrWhiteSpace(p.MenuKey))
                .GroupBy(p => p.MenuKey)
                .ToDictionary(g => g.Key, g => g.Last().IsAllowed, StringComparer.OrdinalIgnoreCase);

            var existing = await _dbContext.ADM_UserMenuPermissions
                .Where(p => p.UserId == userId)
                .ToListAsync();

            foreach (var pair in incoming)
            {
                var row = existing.FirstOrDefault(p =>
                    string.Equals(p.MenuKey, pair.Key, StringComparison.OrdinalIgnoreCase));
                if (row is null)
                {
                    _dbContext.ADM_UserMenuPermissions.Add(new ADM_UserMenuPermission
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

            var stale = existing.Where(p => !incoming.ContainsKey(p.MenuKey)).ToList();
            foreach (var row in stale)
                row.IsActive = false;

            _dbContext.ADM_AuditLogs.Add(new ADM_AuditLog
            {
                EntityName = nameof(ADM_UserMenuPermission),
                EntityId = userId,
                Action = "SaveMenuAccess",
                NewValues = string.Join(", ", incoming.Select(k => $"{k.Key}={k.Value}")),
                UserId = userName,
                Timestamp = DateTime.Now,
                RecordedOn = DateTime.Now,
                RecordedBy = userName
            });

            await _dbContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public async Task ResetAsync(string userId, string userName)
    {
        try
        {
            using var _dbContext = NewContext();
            var rows = await _dbContext.ADM_UserMenuPermissions
                .Where(p => p.UserId == userId)
                .ToListAsync();

            if (rows.Count == 0)
                return;

            _dbContext.ADM_AuditLogs.Add(new ADM_AuditLog
            {
                EntityName = nameof(ADM_UserMenuPermission),
                EntityId = userId,
                Action = "ResetMenuAccess",
                OldValues = string.Join(", ", rows.Select(r => $"{r.MenuKey}={r.IsAllowed}")),
                UserId = userName,
                Timestamp = DateTime.Now,
                RecordedOn = DateTime.Now,
                RecordedBy = userName
            });
            _dbContext.ADM_UserMenuPermissions.RemoveRange(rows);
            await _dbContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }
}
