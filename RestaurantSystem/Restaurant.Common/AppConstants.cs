namespace Restaurant.Common;

/// <summary>Seed roles and system defaults (RMS spec).</summary>
public static class AppConstants
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Cashier = "Cashier";
    public const string Customer = "Customer";
    public const string DeliveryMan = "DeliveryMan";

    public const string DefaultAdminEmail = "admin@rms.local";
    public const string DefaultAdminPassword = "Admin@123";

    public static readonly string[] Roles = { Admin, Manager, Cashier, Customer, DeliveryMan };

    public const decimal DefaultCashierDiscountPercent = 10m;

    // Invoice header / footer — Arvex, Netrakona branding.
    public const string CompanyName = "Arvex";
    public const string CompanyTagline = "Restaurant & Takeaway";
    public const string CompanyAddress = "Netrakona, Bangladesh";
    public const string CompanyPhone = "";
    public const string InvoiceFooterMessage =
        "Thank you for choosing Arvex — good food, good moments. We look forward to serving you again!";
}
