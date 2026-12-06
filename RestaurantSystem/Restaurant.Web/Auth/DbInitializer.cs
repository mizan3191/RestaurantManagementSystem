using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Restaurant.Common;
using Restaurant.DataAccess.DbModel;
using Restaurant.Domain.MENU;

namespace Restaurant.Web.Data;

/// <summary>Creates/updates the database and seeds roles, admin and a small menu.</summary>
public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<RestaurantDbConModel>();

        if (!await PrepareDatabaseAsync(db, logger))
            return;

        await EnsureAppSchemaAsync(db, logger);
        await SeedRolesAsync(sp, logger);
        await SeedAdminAsync(sp, logger);
        await SeedMenuAsync(db, logger);
    }

    /// <summary>
    /// Adds columns that were introduced after the database was first created.
    /// Every statement is guarded, so this is safe to run on every startup.
    /// </summary>
    private static async Task EnsureAppSchemaAsync(RestaurantDbConModel db, ILogger logger)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync("""
                IF COL_LENGTH(N'[dbo].[MNU_Products]', N'AvailableFrom') IS NULL
                    ALTER TABLE [dbo].[MNU_Products] ADD [AvailableFrom] time NULL;
                IF COL_LENGTH(N'[dbo].[MNU_Products]', N'AvailableTo') IS NULL
                    ALTER TABLE [dbo].[MNU_Products] ADD [AvailableTo] time NULL;

                IF COL_LENGTH(N'[dbo].[ORD_Orders]', N'PickupTime') IS NULL
                    ALTER TABLE [dbo].[ORD_Orders] ADD [PickupTime] datetime2 NULL;
                IF COL_LENGTH(N'[dbo].[ORD_Orders]', N'PickupCode') IS NULL
                    ALTER TABLE [dbo].[ORD_Orders] ADD [PickupCode] nvarchar(12) NULL;
                IF COL_LENGTH(N'[dbo].[ORD_Orders]', N'DeliveryAddress') IS NULL
                    ALTER TABLE [dbo].[ORD_Orders] ADD [DeliveryAddress] nvarchar(400) NULL;
                IF COL_LENGTH(N'[dbo].[ORD_Orders]', N'DeliveryPhone') IS NULL
                    ALTER TABLE [dbo].[ORD_Orders] ADD [DeliveryPhone] nvarchar(40) NULL;
                IF COL_LENGTH(N'[dbo].[ORD_Orders]', N'DeliveryLandmark') IS NULL
                    ALTER TABLE [dbo].[ORD_Orders] ADD [DeliveryLandmark] nvarchar(200) NULL;
                IF COL_LENGTH(N'[dbo].[ORD_Orders]', N'ReadyAt') IS NULL
                    ALTER TABLE [dbo].[ORD_Orders] ADD [ReadyAt] datetime2 NULL;
                IF COL_LENGTH(N'[dbo].[ORD_Orders]', N'PickupDeadline') IS NULL
                    ALTER TABLE [dbo].[ORD_Orders] ADD [PickupDeadline] datetime2 NULL;
                IF COL_LENGTH(N'[dbo].[ORD_Orders]', N'PrepaymentRequired') IS NULL
                    ALTER TABLE [dbo].[ORD_Orders] ADD [PrepaymentRequired] bit NOT NULL DEFAULT 0;
                IF COL_LENGTH(N'[dbo].[ORD_Orders]', N'PlacedOnline') IS NULL
                    ALTER TABLE [dbo].[ORD_Orders] ADD [PlacedOnline] bit NOT NULL DEFAULT 0;

                IF OBJECT_ID(N'[dbo].[ACC_Expenses]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [dbo].[ACC_Expenses] (
                        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ACC_Expenses] PRIMARY KEY,
                        [Kind] int NOT NULL,
                        [ExpenseDate] datetime2 NOT NULL,
                        [Category] nvarchar(120) NOT NULL,
                        [ItemName] nvarchar(200) NOT NULL,
                        [Quantity] decimal(18,2) NULL,
                        [Unit] nvarchar(20) NULL,
                        [UnitPrice] decimal(18,2) NOT NULL,
                        [Amount] decimal(18,2) NOT NULL,
                        [Vendor] nvarchar(200) NULL,
                        [PaymentMethod] int NOT NULL,
                        [Notes] nvarchar(500) NULL,
                        [IsActive] bit NOT NULL CONSTRAINT [DF_ACC_Expenses_IsActive] DEFAULT 1,
                        [RecordedBy] nvarchar(256) NULL,
                        [RecordedOn] datetime2 NOT NULL
                    );
                    CREATE INDEX [IX_ACC_Expenses_ExpenseDate_Kind]
                        ON [dbo].[ACC_Expenses] ([ExpenseDate], [Kind]);
                END

                IF OBJECT_ID(N'[dbo].[ACC_CashSettings]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [dbo].[ACC_CashSettings] (
                        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ACC_CashSettings] PRIMARY KEY,
                        [OpeningCash] decimal(18,2) NOT NULL,
                        [OpeningDate] datetime2 NOT NULL,
                        [IsActive] bit NOT NULL CONSTRAINT [DF_ACC_CashSettings_IsActive] DEFAULT 1,
                        [RecordedBy] nvarchar(256) NULL,
                        [RecordedOn] datetime2 NOT NULL
                    );
                END
                """);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not ensure the application upgrade columns.");
        }
    }

    private static async Task<bool> PrepareDatabaseAsync(RestaurantDbConModel db, ILogger logger)
    {
        try
        {
            var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
            if (pending.Length == 0)
                return true;

            // The database can already contain the schema from older migrations whose files
            // were removed from the project. Do not try to CREATE the same tables again —
            // record the current migrations as applied and carry on.
            if (await SchemaAlreadyExistsAsync(db))
            {
                logger.LogWarning(
                    "Schema exists but migrations [{Migrations}] are missing from __EFMigrationsHistory; baselining them.",
                    string.Join(", ", pending));
                await BaselineAsync(db, pending);
                return true;
            }

            await db.Database.MigrateAsync();
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Database setup failed — check the connection string and migration history.");
            return false;
        }
    }

    private static async Task<bool> SchemaAlreadyExistsAsync(RestaurantDbConModel db)
    {
        var expected = db.Model.GetEntityTypes()
            .Select(entity => entity.GetTableName())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var existing = await db.Database.SqlQueryRaw<string>(
            "SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE'")
            .ToListAsync();

        return expected.All(table => existing.Contains(table!, StringComparer.OrdinalIgnoreCase));
    }

    private static async Task BaselineAsync(RestaurantDbConModel db, IEnumerable<string> migrations)
    {
        await db.Database.ExecuteSqlRawAsync("""
            IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
            BEGIN
                CREATE TABLE [__EFMigrationsHistory] (
                    [MigrationId] nvarchar(150) NOT NULL,
                    [ProductVersion] nvarchar(32) NOT NULL,
                    CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
                );
            END
            """);

        var productVersion = typeof(RestaurantDbConModel).Assembly.GetName().Version?.ToString() ?? "10.0.0";
        foreach (var id in migrations)
        {
            await db.Database.ExecuteSqlRawAsync(
                "IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = {0}) " +
                "INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES ({0}, {1})",
                id, productVersion);
        }
    }

    private static async Task SeedRolesAsync(IServiceProvider sp, ILogger logger)
    {
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in AppConstants.Roles)
        {
            if (await roleManager.RoleExistsAsync(role))
                continue;

            var result = await roleManager.CreateAsync(new IdentityRole(role));
            if (!result.Succeeded)
                logger.LogWarning("Role '{Role}' was not created: {Errors}", role,
                    string.Join("; ", result.Errors.Select(e => e.Description)));
        }
    }

    private static async Task SeedAdminAsync(IServiceProvider sp, ILogger logger)
    {
        var config = sp.GetRequiredService<IConfiguration>();
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();

        // Set SeedAdmin__Email / SeedAdmin__Password as environment variables in deployment.
        var email = config["SeedAdmin:Email"] ?? AppConstants.DefaultAdminEmail;
        var password = config["SeedAdmin:Password"] ?? AppConstants.DefaultAdminPassword;

        if (password == AppConstants.DefaultAdminPassword)
            logger.LogWarning(
                "Seed admin uses the built-in development password. Set SeedAdmin__Password before deployment.");

        var admin = await userManager.FindByEmailAsync(email);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = "System Administrator"
            };

            // Identity hashes the password with a per-user salt before writing AspNetUsers.PasswordHash.
            var created = await userManager.CreateAsync(admin, password);
            if (!created.Succeeded)
            {
                logger.LogWarning("Admin seed failed: {Errors}",
                    string.Join("; ", created.Errors.Select(e => e.Description)));
                return;
            }
        }

        if (!await userManager.IsInRoleAsync(admin, AppConstants.Admin))
        {
            var assigned = await userManager.AddToRoleAsync(admin, AppConstants.Admin);
            if (!assigned.Succeeded)
                logger.LogWarning("Admin role assignment failed: {Errors}",
                    string.Join("; ", assigned.Errors.Select(e => e.Description)));
        }
    }

    private static async Task SeedMenuAsync(RestaurantDbConModel db, ILogger logger)
    {
        try
        {
            if (await db.MNU_Categories.AnyAsync())
                return;

            db.MNU_Categories.Add(new MNU_Category
            {
                Name = "Beverages", DisplayOrder = 1, IsActive = true,
                RecordedBy = "seed", RecordedOn = DateTime.Now
            });
            await db.SaveChangesAsync();

            var beverage = await db.MNU_Categories.FirstAsync();
            db.MNU_Products.Add(new MNU_Product
            {
                Name = "Classic Coffee", Price = 120m, CategoryId = beverage.Id,
                IsActive = true, RecordedBy = "seed", RecordedOn = DateTime.Now
            });
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Sample menu seed was skipped.");
        }
    }
}
