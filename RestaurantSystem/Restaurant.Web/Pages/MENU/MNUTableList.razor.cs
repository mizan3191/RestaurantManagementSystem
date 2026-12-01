using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.ORD;

namespace Restaurant.Web.Pages.MENU;

public partial class MNUTableList(IMNUCatalog catalog, IDbLogger logger) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly IDbLogger m_Log = logger;

    public IList<ORD_Table> TableList { get; set; } = new List<ORD_Table>();
    public string NewTableNo { get; set; } = string.Empty;
    public int NewCapacity { get; set; } = 2;

    protected override async Task OnInitializedAsync()
    {
        try { await LoadAsync(); }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task LoadAsync() => TableList = await Task.Run(() => m_Catalog.GetAllTables());

    private async Task AddTableAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(NewTableNo)) return;
            var userName = await CurrentUserNameAsync();
            await Task.Run(() => m_Catalog.CreateTable(new ORD_Table
            {
                TableNo = NewTableNo, Capacity = NewCapacity, IsActive = true,
                RecordedBy = userName, RecordedOn = DateTime.Now
            }));
            NewTableNo = string.Empty;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task ToggleOccupiedAsync(ORD_Table table)
    {
        try
        {
            table.IsOccupied = !table.IsOccupied;
            await Task.Run(() => m_Catalog.UpdateTable(table));
            await LoadAsync();
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }
}
