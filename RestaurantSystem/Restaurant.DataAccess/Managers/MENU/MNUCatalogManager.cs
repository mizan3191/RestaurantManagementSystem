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
    public MNUCatalogManager(RestaurantDbConModel context) : base(context) { }

    #region Category

    public IList<MNU_Category> GetAllCategories()
    {
        try
        {
            return dbModel.MNU_Categories.AsNoTracking()
                .OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToList();
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public MNU_Category? GetCategory(int categoryId)
    {
        try { return FindEntity<MNU_Category>(categoryId); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public int CreateCategory(MNU_Category entity)
    {
        try { return AddUpdateEntity(entity); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public bool UpdateCategory(MNU_Category entity)
    {
        try { return UpdateAndArchiveEntity(entity, FindEntity<MNU_Category>(entity.Id)); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    #endregion Category

    #region Product

    public IList<MNU_ProductListDTO> GetAllProducts()
    {
        try { return GetListData<MNU_ProductListDTO>("EXEC GetAllProducts"); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public MNU_Product? GetProduct(int productId)
    {
        try { return FindEntity<MNU_Product>(productId); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public IList<MNU_ProductSize> GetProductSizes(int productId)
    {
        try
        {
            return dbModel.MNU_ProductSizes.AsNoTracking()
                .Where(s => s.ProductId == productId && s.IsActive).ToList();
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public int CreateProduct(MNU_Product entity)
    {
        try { return AddUpdateEntity(entity); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public bool UpdateProduct(MNU_Product entity)
    {
        try { return UpdateAndArchiveEntity(entity, FindEntity<MNU_Product>(entity.Id)); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    #endregion Product

    #region Product size

    public IList<MNU_ProductSize> GetAllProductSizes()
    {
        try
        {
            return dbModel.MNU_ProductSizes.AsNoTracking()
                .OrderBy(s => s.ProductId).ThenBy(s => s.SizeName).ToList();
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public MNU_ProductSize? GetProductSize(int productSizeId)
    {
        try { return FindEntity<MNU_ProductSize>(productSizeId); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public int CreateProductSize(MNU_ProductSize entity)
    {
        try { return AddUpdateEntity(entity); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public bool UpdateProductSize(MNU_ProductSize entity)
    {
        try { return UpdateAndArchiveEntity(entity, FindEntity<MNU_ProductSize>(entity.Id)); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    #endregion Product size

    #region Addon

    public IList<MNU_Addon> GetAllAddons()
    {
        try { return GetAllEntitiesNoTracking<MNU_Addon>(); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public MNU_Addon? GetAddon(int addonId)
    {
        try { return FindEntity<MNU_Addon>(addonId); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public int CreateAddon(MNU_Addon entity)
    {
        try { return AddUpdateEntity(entity); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public bool UpdateAddon(MNU_Addon entity)
    {
        try { return UpdateAndArchiveEntity(entity, FindEntity<MNU_Addon>(entity.Id)); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    #endregion Addon

    #region SetMenu

    public IList<MNU_SetMenuListDTO> GetAllSetMenus()
    {
        try { return GetListData<MNU_SetMenuListDTO>("EXEC GetAllSetMenus"); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public MNU_SetMenu? GetSetMenu(int setMenuId)
    {
        try
        {
            return dbModel.MNU_SetMenus.AsNoTracking().Include(s => s.Items)
                .FirstOrDefault(s => s.Id == setMenuId);
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public int CreateSetMenu(MNU_SetMenu entity)
    {
        try { return AddUpdateEntity(entity); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public bool UpdateSetMenu(MNU_SetMenu entity)
    {
        try { return UpdateAndArchiveEntity(entity, FindEntity<MNU_SetMenu>(entity.Id)); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public IList<MNU_SetMenuItem> GetSetMenuItems(int setMenuId)
    {
        try
        {
            return dbModel.MNU_SetMenuItems.AsNoTracking()
                .Where(i => i.SetMenuId == setMenuId)
                .OrderBy(i => i.Id).ToList();
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public int CreateSetMenuItem(MNU_SetMenuItem entity)
    {
        try { return AddUpdateEntity(entity); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public bool UpdateSetMenuItem(MNU_SetMenuItem entity)
    {
        try { return UpdateAndArchiveEntity(entity, FindEntity<MNU_SetMenuItem>(entity.Id)); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public bool DeleteSetMenuItem(int setMenuItemId)
    {
        try
        {
            var entity = FindEntity<MNU_SetMenuItem>(setMenuItemId);
            if (entity is null) return false;

            dbModel.MNU_SetMenuItems.Remove(entity);
            dbModel.SaveChanges();
            return true;
        }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    #endregion SetMenu

    #region Table

    public IList<ORD_Table> GetAllTables()
    {
        try { return GetAllEntitiesNoTracking<ORD_Table>(); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public ORD_Table? GetTable(int tableId)
    {
        try { return FindEntity<ORD_Table>(tableId); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public int CreateTable(ORD_Table entity)
    {
        try { return AddUpdateEntity(entity); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    public bool UpdateTable(ORD_Table entity)
    {
        try { return UpdateAndArchiveEntity(entity, FindEntity<ORD_Table>(entity.Id)); }
        catch (Exception ex) { Debug.WriteLine(ex.ToString()); throw; }
    }

    #endregion Table
}
