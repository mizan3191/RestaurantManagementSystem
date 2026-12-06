using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Restaurant.Domain.ACC;
using Restaurant.Domain.ADM;
using Restaurant.Domain.CHT;
using Restaurant.Domain.CUS;
using Restaurant.Domain.DLV;
using Restaurant.Domain.MENU;
using Restaurant.Domain.ORD;
using Restaurant.Domain.PAY;

namespace Restaurant.DataAccess.DbModel;

/// <summary>
/// EF Core context. Insert-only file: add new DbSet lines, never reshape existing ones.
/// </summary>
public class RestaurantDbConModel : IdentityDbContext<ApplicationUser>
{
    public RestaurantDbConModel(DbContextOptions<RestaurantDbConModel> options) : base(options) { }

    // MENU
    public DbSet<MNU_Category> MNU_Categories { get; set; }
    public DbSet<MNU_Product> MNU_Products { get; set; }
    public DbSet<MNU_ProductSize> MNU_ProductSizes { get; set; }
    public DbSet<MNU_Addon> MNU_Addons { get; set; }
    public DbSet<MNU_SetMenu> MNU_SetMenus { get; set; }
    public DbSet<MNU_SetMenuItem> MNU_SetMenuItems { get; set; }

    // ORDER
    public DbSet<ORD_Table> ORD_Tables { get; set; }
    public DbSet<ORD_Order> ORD_Orders { get; set; }
    public DbSet<ORD_OrderItem> ORD_OrderItems { get; set; }
    public DbSet<ORD_OrderStatusHistory> ORD_OrderStatusHistories { get; set; }

    // PAYMENT
    public DbSet<PAY_Payment> PAY_Payments { get; set; }
    public DbSet<PAY_Discount> PAY_Discounts { get; set; }

    // ACCOUNTS (purchases, expenses, cash drawer)
    public DbSet<ACC_Expense> ACC_Expenses { get; set; }
    public DbSet<ACC_CashSetting> ACC_CashSettings { get; set; }

    // DELIVERY
    public DbSet<DLV_DeliveryMan> DLV_DeliveryMen { get; set; }

    // CUSTOMER
    public DbSet<CUS_CustomerProfile> CUS_CustomerProfiles { get; set; }

    // AUDIT
    public DbSet<ADM_AuditLog> ADM_AuditLogs { get; set; }
    public DbSet<ADM_ErrorLog> ADM_ErrorLogs { get; set; }
    public DbSet<ADM_UserMenuPermission> ADM_UserMenuPermissions { get; set; }
    public DbSet<ADM_ProjectDocument> ADM_ProjectDocuments { get; set; }

    // CHAT
    public DbSet<CHT_Conversation> CHT_Conversations { get; set; }
    public DbSet<CHT_Message> CHT_Messages { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<MNU_Product>()
            .HasOne(p => p.Category).WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<MNU_ProductSize>()
            .HasOne(s => s.Product).WithMany(p => p.Sizes)
            .HasForeignKey(s => s.ProductId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<MNU_SetMenuItem>()
            .HasOne(i => i.SetMenu).WithMany(s => s.Items)
            .HasForeignKey(i => i.SetMenuId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ORD_OrderItem>()
            .HasOne(i => i.Order).WithMany(o => o.Items)
            .HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ORD_OrderStatusHistory>()
            .HasOne(h => h.Order).WithMany(o => o.StatusHistories)
            .HasForeignKey(h => h.OrderId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ORD_Order>()
            .HasIndex(o => o.OrderNumber).IsUnique();

        modelBuilder.Entity<CUS_CustomerProfile>()
            .HasIndex(c => c.UserId).IsUnique();

        modelBuilder.Entity<ADM_UserMenuPermission>()
            .HasIndex(p => new { p.UserId, p.MenuKey }).IsUnique();

        modelBuilder.Entity<ADM_UserMenuPermission>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ORD_Order>()
            .HasOne<DLV_DeliveryMan>().WithMany()
            .HasForeignKey(o => o.DeliveryManId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<PAY_Payment>()
            .HasOne<ORD_Order>().WithMany()
            .HasForeignKey(p => p.OrderId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ACC_Expense>()
            .HasIndex(e => new { e.ExpenseDate, e.Kind });

        modelBuilder.Entity<CHT_Message>()
            .HasOne(m => m.Conversation).WithMany(c => c.Messages)
            .HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<CHT_Conversation>()
            .HasIndex(c => c.CustomerId).IsUnique();

        // Money columns: one rule for every decimal property.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties()
                         .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
            {
                property.SetColumnType("decimal(18,2)");
            }
        }
    }
}
