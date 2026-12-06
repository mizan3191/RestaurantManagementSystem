using Restaurant.Domain.MENU;
using Restaurant.Domain.ORD;

namespace Restaurant.DataAccess.Ifaces.MENU;

public interface IMNUCatalog
{
    #region Category
    IList<MNU_Category> GetAllCategories();
    MNU_Category? GetCategory(int categoryId);
    int CreateCategory(MNU_Category entity);
    bool UpdateCategory(MNU_Category entity);
    #endregion Category

    #region Product
    IList<MNU_ProductListDTO> GetAllProducts();
    MNU_Product? GetProduct(int productId);
    IList<MNU_ProductSize> GetProductSizes(int productId);
    int CreateProduct(MNU_Product entity);
    bool UpdateProduct(MNU_Product entity);
    #endregion Product

    #region Product size
    IList<MNU_ProductSize> GetAllProductSizes();
    MNU_ProductSize? GetProductSize(int productSizeId);
    int CreateProductSize(MNU_ProductSize entity);
    bool UpdateProductSize(MNU_ProductSize entity);
    #endregion Product size

    #region Addon
    IList<MNU_Addon> GetAllAddons();
    MNU_Addon? GetAddon(int addonId);
    int CreateAddon(MNU_Addon entity);
    bool UpdateAddon(MNU_Addon entity);
    #endregion Addon

    #region SetMenu
    IList<MNU_SetMenuListDTO> GetAllSetMenus();

    /// <summary>Every active set-menu item across all combos, with product names resolved.</summary>
    IList<MNU_SetMenuContentDTO> GetAllSetMenuContents();
    MNU_SetMenu? GetSetMenu(int setMenuId);
    int CreateSetMenu(MNU_SetMenu entity);
    bool UpdateSetMenu(MNU_SetMenu entity);
    IList<MNU_SetMenuItem> GetSetMenuItems(int setMenuId);
    int CreateSetMenuItem(MNU_SetMenuItem entity);
    bool UpdateSetMenuItem(MNU_SetMenuItem entity);
    bool DeleteSetMenuItem(int setMenuItemId);
    #endregion SetMenu

    #region Table
    IList<ORD_Table> GetAllTables();
    ORD_Table? GetTable(int tableId);
    int CreateTable(ORD_Table entity);
    bool UpdateTable(ORD_Table entity);
    #endregion Table
}
