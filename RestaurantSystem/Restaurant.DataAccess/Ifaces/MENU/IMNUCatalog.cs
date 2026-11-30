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

    #region Addon & SetMenu
    IList<MNU_Addon> GetAllAddons();
    IList<MNU_SetMenuListDTO> GetAllSetMenus();
    MNU_SetMenu? GetSetMenu(int setMenuId);
    int CreateSetMenu(MNU_SetMenu entity);
    bool UpdateSetMenu(MNU_SetMenu entity);
    #endregion Addon & SetMenu

    #region Table
    IList<ORD_Table> GetAllTables();
    ORD_Table? GetTable(int tableId);
    int CreateTable(ORD_Table entity);
    bool UpdateTable(ORD_Table entity);
    #endregion Table
}
