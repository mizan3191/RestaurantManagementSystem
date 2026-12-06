using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.DataAccess.Managers.Common;
using Restaurant.Domain.MENU;
using Restaurant.Domain.ORD;

namespace Restaurant.DataAccess.Managers.MENU;

public class MNUCatalogManager : BaseDataManager, IMNUCatalog
{
    public MNUCatalogManager(IDbContextFactory<RestaurantDbConModel> contextFactory) : base(contextFactory)
    {
    }

    #region Category

    public IList<MNU_Category> GetAllCategories()
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.MNU_Categories
                .AsNoTracking()
                .OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
                .ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public MNU_Category? GetCategory(int categoryId)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.MNU_Categories.FirstOrDefault(c => c.Id == categoryId);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public int CreateCategory(MNU_Category entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.MNU_Categories.Add(entity);
            _dbContext.SaveChanges();
            return entity.Id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateCategory(MNU_Category entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.MNU_Categories.Update(entity);
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion Category

    #region Product

    public IList<MNU_ProductListDTO> GetAllProducts()
    {
        try
        {
            using var _dbContext = NewContext();

            // Projected with EF instead of the legacy stored procedure so the
            // serving window columns are always available (and new databases
            // do not depend on a manually deployed procedure).
            return (from p in _dbContext.MNU_Products.AsNoTracking()
                    join c in _dbContext.MNU_Categories.AsNoTracking()
                        on p.CategoryId equals c.Id into categories
                    from c in categories.DefaultIfEmpty()
                    where p.IsActive
                    orderby c == null ? 0 : c.DisplayOrder, p.Name
                    select new MNU_ProductListDTO
                    {
                        Id = p.Id,
                        Name = p.Name,
                        CategoryId = p.CategoryId,
                        CategoryName = c == null ? string.Empty : c.Name,
                        Price = p.Price,
                        HasSize = p.HasSize,
                        IsActive = p.IsActive,
                        HasImage = p.ImageData != null,
                        AvailableFrom = p.AvailableFrom,
                        AvailableTo = p.AvailableTo
                    }).ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public MNU_Product? GetProduct(int productId)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.MNU_Products.FirstOrDefault(c => c.Id == productId);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public IList<MNU_ProductSize> GetProductSizes(int productId)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.MNU_ProductSizes
                .AsNoTracking()
                .Where(s => s.ProductId == productId && s.IsActive)
                .ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public int CreateProduct(MNU_Product entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.MNU_Products.Add(entity);
            _dbContext.SaveChanges();
            return entity.Id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateProduct(MNU_Product entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.MNU_Products.Update(entity);
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion Product

    #region Product size

    public IList<MNU_ProductSize> GetAllProductSizes()
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.MNU_ProductSizes
                .AsNoTracking()
                .OrderBy(s => s.ProductId).ThenBy(s => s.SizeName)
                .ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public MNU_ProductSize? GetProductSize(int productSizeId)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.MNU_ProductSizes.FirstOrDefault(c => c.Id == productSizeId);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public int CreateProductSize(MNU_ProductSize entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.MNU_ProductSizes.Add(entity);
            _dbContext.SaveChanges();
            return entity.Id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateProductSize(MNU_ProductSize entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.MNU_ProductSizes.Update(entity);
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion Product size

    #region Addon

    public IList<MNU_Addon> GetAllAddons()
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.MNU_Addons.AsNoTracking().ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public MNU_Addon? GetAddon(int addonId)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.MNU_Addons.FirstOrDefault(c => c.Id == addonId);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public int CreateAddon(MNU_Addon entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.MNU_Addons.Add(entity);
            _dbContext.SaveChanges();
            return entity.Id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateAddon(MNU_Addon entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.MNU_Addons.Update(entity);
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion Addon

    #region SetMenu

    public IList<MNU_SetMenuListDTO> GetAllSetMenus()
    {
        try
        {
            return GetListData<MNU_SetMenuListDTO>("EXEC GetAllSetMenus");
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public IList<MNU_SetMenuContentDTO> GetAllSetMenuContents()
    {
        try
        {
            using var _dbContext = NewContext();
            // One query for every combo — the customer menu groups the rows by SetMenuId.
            return _dbContext.MNU_SetMenuItems
                .AsNoTracking()
                .Where(i => i.IsActive)
                .Join(_dbContext.MNU_Products,
                      i => i.ProductId,
                      p => p.Id,
                      (i, p) => new MNU_SetMenuContentDTO
                      {
                          SetMenuId = i.SetMenuId,
                          ProductName = p.Name,
                          Quantity = i.Quantity
                      })
                .OrderBy(c => c.SetMenuId)
                .ThenBy(c => c.ProductName)
                .ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public MNU_SetMenu? GetSetMenu(int setMenuId)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.MNU_SetMenus
                .AsNoTracking()
                .Include(s => s.Items)
                .FirstOrDefault(s => s.Id == setMenuId);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public int CreateSetMenu(MNU_SetMenu entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.MNU_SetMenus.Add(entity);
            _dbContext.SaveChanges();
            return entity.Id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateSetMenu(MNU_SetMenu entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.MNU_SetMenus.Update(entity);
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public IList<MNU_SetMenuItem> GetSetMenuItems(int setMenuId)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.MNU_SetMenuItems
                .AsNoTracking()
                .Where(i => i.SetMenuId == setMenuId)
                .OrderBy(i => i.Id)
                .ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public int CreateSetMenuItem(MNU_SetMenuItem entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.MNU_SetMenuItems.Add(entity);
            _dbContext.SaveChanges();
            return entity.Id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateSetMenuItem(MNU_SetMenuItem entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.MNU_SetMenuItems.Update(entity);
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool DeleteSetMenuItem(int setMenuItemId)
    {
        try
        {
            using var _dbContext = NewContext();
            var entity = _dbContext.MNU_SetMenuItems.Find(setMenuItemId);
            if (entity is null) return false;
            _dbContext.MNU_SetMenuItems.Remove(entity);
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion SetMenu

    #region Table

    public IList<ORD_Table> GetAllTables()
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.ORD_Tables.AsNoTracking().ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public ORD_Table? GetTable(int tableId)
    {
        try
        {
            using var _dbContext = NewContext();
            return _dbContext.ORD_Tables.FirstOrDefault(c => c.Id == tableId);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public int CreateTable(ORD_Table entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.ORD_Tables.Add(entity);
            _dbContext.SaveChanges();
            return entity.Id;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    public bool UpdateTable(ORD_Table entity)
    {
        try
        {
            using var _dbContext = NewContext();
            _dbContext.ORD_Tables.Update(entity);
            _dbContext.SaveChanges();
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            throw;
        }
    }

    #endregion Table
}
