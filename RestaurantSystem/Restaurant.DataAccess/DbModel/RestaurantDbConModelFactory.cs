using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Restaurant.DataAccess.DbModel;

/// <summary>
/// Design-time factory so `dotnet ef migrations add ...` can construct the context
/// without booting the whole web app (which needs Identity, auth and the web host).
///
/// Only the EF CLI uses this — the running app resolves its own options through
/// AddDataAccess. The connection string therefore comes from an environment
/// variable (or the local default) rather than appsettings.
/// </summary>
public class RestaurantDbConModelFactory : IDesignTimeDbContextFactory<RestaurantDbConModel>
{
    public RestaurantDbConModel CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? @"Server=DESKTOP-QJN4D7V\SQLEXPRESS;Database=RestaurantManagement;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<RestaurantDbConModel>()
            .UseSqlServer(connectionString)
            .Options;

        return new RestaurantDbConModel(options);
    }
}
