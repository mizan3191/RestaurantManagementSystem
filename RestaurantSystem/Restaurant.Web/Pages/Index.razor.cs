using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;
using Restaurant.Common;
using Restaurant.DataAccess.Ifaces.ADM;
using Restaurant.DataAccess.Ifaces.MENU;
using Restaurant.Domain.ADM;
using Restaurant.Domain.MENU;
using Restaurant.Web.Models;

namespace Restaurant.Web.Pages;

public partial class Index(
    IMNUCatalog catalog,
    CustomerCart cart,
    IDbLogger logger,
    IADMProjectDocument projectDocs,
    AuthenticationStateProvider authState) : SecurityPage
{
    private readonly IMNUCatalog m_Catalog = catalog;
    private readonly CustomerCart m_Cart = cart;
    private readonly IDbLogger m_Log = logger;
    private readonly IADMProjectDocument m_ProjectDocs = projectDocs;
    private readonly AuthenticationStateProvider m_AuthState = authState;

    private int m_SelectedLocationIndex;
    private bool m_ShowHours;
    private GalleryPhoto? m_LightboxPhoto;
    private string? m_ActionModal;
    private bool m_InquirySubmitted;
    private string m_InquiryName = string.Empty;
    private string m_InquiryEmail = string.Empty;
    private string m_InquiryGuests = string.Empty;
    private string m_InquiryNotes = string.Empty;
    private int m_GiftAmount = 50;
    private string? m_ToastMessage;

    // ── Image URLs: resolved from DB, fall back to hardcoded defaults ──────
    private const string FallbackHeroImage        = "/images/landing/hero-bg.jpg";
    private const string FallbackCateringBg       = "https://images.unsplash.com/photo-1666025959946-f53c44d972d4?auto=format&fit=crop&w=1800&q=85";
    private const string FallbackCateringCard     = "https://images.unsplash.com/photo-1599974579688-8dbdd335c77f?auto=format&fit=crop&w=1200&q=85";
    private const string FallbackFoodTruckBg      = "https://images.unsplash.com/photo-1464219222984-216ebffaaf85?auto=format&fit=crop&w=1800&q=85";
    private const string FallbackFoodTruckCard    = "https://images.unsplash.com/photo-1636552551853-e1e621817222?auto=format&fit=crop&w=1200&q=85";

    public string HeroImage        { get; private set; } = FallbackHeroImage;
    public string CateringBgImage  { get; private set; } = FallbackCateringBg;
    public string CateringCardImage{ get; private set; } = FallbackCateringCard;
    public string FoodTruckBgImage { get; private set; } = FallbackFoodTruckBg;
    public string FoodTruckCardImage{ get; private set; } = FallbackFoodTruckCard;

    // These are populated at init from DB; fall back to Unsplash when empty.
    public IReadOnlyList<GalleryPhoto> FoodGallery { get; private set; } = Array.Empty<GalleryPhoto>();
    public IReadOnlyList<GalleryPhoto> LocationGallery { get; private set; } = Array.Empty<GalleryPhoto>();

    private static readonly IReadOnlyList<GalleryPhoto> FallbackFoodGallery =
    [
        new("Crispy Birria Tacos & Consomme", "/images/landing/gift-cards.jpg"),
        new("Signature Street Tacos", "https://images.unsplash.com/photo-1599974579688-8dbdd335c77f?auto=format&fit=crop&w=1000&q=80"),
        new("Loaded Queso Nachos", "https://images.unsplash.com/photo-1636552551853-e1e621817222?auto=format&fit=crop&w=1000&q=80"),
        new("Fiesta Taco Platter", "https://images.unsplash.com/photo-1666025959946-f53c44d972d4?auto=format&fit=crop&w=1000&q=80"),
        new("The Taco Trio", "https://images.unsplash.com/photo-1464219222984-216ebffaaf85?auto=format&fit=crop&w=1000&q=80"),
        new("Evening Cantina Spread", "https://images.unsplash.com/photo-1555242301-090c3211ae73?auto=format&fit=crop&w=1000&q=80"),
        new("Cheese-Crusted Quesabirria", "/images/landing/gift-cards.jpg"),
        new("Cilantro Lime Carne Tacos", "https://images.unsplash.com/photo-1599974579688-8dbdd335c77f?auto=format&fit=crop&w=1000&q=80"),
        new("House Salsa & Chips", "https://images.unsplash.com/photo-1636552551853-e1e621817222?auto=format&fit=crop&w=1000&q=80")
    ];

    private static readonly IReadOnlyList<GalleryPhoto> FallbackLocationGallery =
    [
        new("Netrakona Flagship Dining", "https://images.unsplash.com/photo-1555242301-090c3211ae73?auto=format&fit=crop&w=1000&q=80"),
        new("Vibrant Fiesta Counter", "https://images.unsplash.com/photo-1666025959946-f53c44d972d4?auto=format&fit=crop&w=1000&q=80"),
        new("Taco Craft Station", "https://images.unsplash.com/photo-1599974579688-8dbdd335c77f?auto=format&fit=crop&w=1000&q=80"),
        new("Late-Night Patio Vibe", "https://images.unsplash.com/photo-1464219222984-216ebffaaf85?auto=format&fit=crop&w=1000&q=80"),
        new("Signature Birria Kitchen", "/images/landing/gift-cards.jpg"),
        new("Group & Party Table", "https://images.unsplash.com/photo-1636552551853-e1e621817222?auto=format&fit=crop&w=1000&q=80"),
        new("Fresh Salsa Bar", "https://images.unsplash.com/photo-1599974579688-8dbdd335c77f?auto=format&fit=crop&w=1000&q=80"),
        new("Chef's Tasting Counter", "https://images.unsplash.com/photo-1555242301-090c3211ae73?auto=format&fit=crop&w=1000&q=80"),
        new("Weekend Celebration", "https://images.unsplash.com/photo-1666025959946-f53c44d972d4?auto=format&fit=crop&w=1000&q=80")
    ];

    private static readonly string[] FallbackFeaturedImageUrls =
    [
        "https://images.unsplash.com/photo-1666025959946-f53c44d972d4?auto=format&fit=crop&w=900&q=80",
        "/images/landing/gift-cards.jpg",
        "https://images.unsplash.com/photo-1599974579688-8dbdd335c77f?auto=format&fit=crop&w=900&q=80",
        "https://images.unsplash.com/photo-1464219222984-216ebffaaf85?auto=format&fit=crop&w=900&q=80",
        "https://images.unsplash.com/photo-1636552551853-e1e621817222?auto=format&fit=crop&w=900&q=80",
        "https://images.unsplash.com/photo-1555242301-090c3211ae73?auto=format&fit=crop&w=900&q=80",
        "https://images.unsplash.com/photo-1599974579688-8dbdd335c77f?auto=format&fit=crop&w=900&q=80",
        "https://images.unsplash.com/photo-1464219222984-216ebffaaf85?auto=format&fit=crop&w=900&q=80"
    ];

    public List<FeaturedCardItem> FeaturedItems { get; } = new();

    public IReadOnlyList<FaqItem> FaqItems { get; } =
    [
        new("What are you known for?",
            "We are famous for crispy cheese-crusted birria tacos served with rich dipping consomme, Bang Bang shrimp tacos, loaded street corn, and warm cinnamon sugar churros."),
        new("What meals do you serve?",
            "We serve lunch, dinner, late-night cravings, family platters, and full catering spreads — from street tacos and bowls to nachos, quesadillas, and craft beverages."),
        new("Do you offer delivery or takeout?",
            "Yes! Order online directly through our menu for fast pickup or tracked doorstep delivery. Look out for Taco Tuesday promos at checkout."),
        new("What areas do you serve?",
            $"Our flagship kitchen serves {AppConstants.CompanyAddress}, with partner kitchens and catering coverage expanding across Dhaka, Chattogram, Sylhet, and beyond.")
    ];

    public IReadOnlyList<LocationItem> Locations { get; } =
    [
        new("Netrakona", "Netrakona Main", "14 Station Road", "Netrakona 2400, Bangladesh", "+880 1700-000101", "+8801700000101", "netrakona@arvex-kitchen.local"),
        new("Gulshan", "Dhaka Gulshan 2", "House 22, Road 71", "Gulshan 2, Dhaka 1212", "+880 1700-000102", "+8801700000102", "gulshan@arvex-kitchen.local"),
        new("Banani", "Dhaka Banani", "Block E, Road 11", "Banani, Dhaka 1213", "+880 1700-000103", "+8801700000103", "banani@arvex-kitchen.local"),
        new("Dhanmondi", "Dhaka Dhanmondi", "Satmasjid Road 27", "Dhanmondi, Dhaka 1209", "+880 1700-000104", "+8801700000104", "dhanmondi@arvex-kitchen.local"),
        new("Uttara", "Dhaka Uttara", "Sector 11, Garib-E-Newaz Ave", "Uttara, Dhaka 1230", "+880 1700-000105", "+8801700000105", "uttara@arvex-kitchen.local"),
        new("Chattogram", "Chattogram GEC", "CDA Avenue, GEC Circle", "Chattogram 4000", "+880 1700-000106", "+8801700000106", "chattogram@arvex-kitchen.local"),
        new("Sylhet", "Sylhet Zindabazar", "Al-Hamra Arcade Lane", "Sylhet 3100", "+880 1700-000107", "+8801700000107", "sylhet@arvex-kitchen.local"),
        new("Miramar", "Miramar, FL", "14417 Miramar Pkwy", "Miramar, FL 33027", "(954) 555-0148", "+19545550148", "miramar@arvex-kitchen.local"),
        new("Brickell", "Brickell, FL", "901 S Miami Ave", "Miami, FL 33130", "(305) 555-0182", "+13055550182", "brickell@arvex-kitchen.local")
    ];

    private LocationItem SelectedLocation => Locations[m_SelectedLocationIndex];

    protected override async Task OnInitializedAsync()
    {
        try
        {
            // ── Load images from DB, fall back to hardcoded defaults ──────────
            var allDocs = await Task.Run(() => m_ProjectDocs.GetAllDocuments());

            string DbImageUrl(string type, int index = 0)
            {
                var match = allDocs
                    .Where(d => d.DocumentType == type && d.IsActive)
                    .OrderBy(d => d.DisplayOrder)
                    .Skip(index)
                    .FirstOrDefault();
                return match is not null ? $"/api/document-image/{match.Id}" : string.Empty;
            }

            HeroImage         = DbImageUrl(DocumentType.Hero)        is { Length: > 0 } h  ? h  : FallbackHeroImage;
            CateringBgImage   = DbImageUrl(DocumentType.CateringBg)  is { Length: > 0 } cb ? cb : FallbackCateringBg;
            CateringCardImage = DbImageUrl(DocumentType.CateringCard) is { Length: > 0 } cc ? cc : FallbackCateringCard;
            FoodTruckBgImage  = DbImageUrl(DocumentType.FoodTruckBg)  is { Length: > 0 } fb ? fb : FallbackFoodTruckBg;
            FoodTruckCardImage= DbImageUrl(DocumentType.FoodTruckCard) is { Length: > 0 } fc ? fc : FallbackFoodTruckCard;

            var dbFoodGallery = allDocs
                .Where(d => d.DocumentType == DocumentType.FoodGallery && d.IsActive)
                .OrderBy(d => d.DisplayOrder)
                .Select(d => new GalleryPhoto(d.Title, $"/api/document-image/{d.Id}"))
                .ToList();
            FoodGallery = dbFoodGallery.Count > 0 ? dbFoodGallery : FallbackFoodGallery;

            var dbLocationGallery = allDocs
                .Where(d => d.DocumentType == DocumentType.LocationGallery && d.IsActive)
                .OrderBy(d => d.DisplayOrder)
                .Select(d => new GalleryPhoto(d.Title, $"/api/document-image/{d.Id}"))
                .ToList();
            LocationGallery = dbLocationGallery.Count > 0 ? dbLocationGallery : FallbackLocationGallery;

            var dbFeaturedImages = allDocs
                .Where(d => d.DocumentType == DocumentType.FeaturedItem && d.IsActive)
                .OrderBy(d => d.DisplayOrder)
                .Select(d => (Title: d.Title, Url: $"/api/document-image/{d.Id}"))
                .ToList();

            // Build fallback featured image list mixing DB images with Unsplash defaults
            var fallbackFeaturedItems = new (string Name, string Url)[]
            {
                ("Party Platter",            dbFeaturedImages.Count > 0 ? dbFeaturedImages[0 % dbFeaturedImages.Count].Url : FallbackFeaturedImageUrls[0]),
                ("Birria Tacos",             dbFeaturedImages.Count > 0 ? dbFeaturedImages[1 % dbFeaturedImages.Count].Url : FallbackFeaturedImageUrls[1]),
                ("Bang Bang Shrimp Tacos",   dbFeaturedImages.Count > 0 ? dbFeaturedImages[2 % dbFeaturedImages.Count].Url : FallbackFeaturedImageUrls[2]),
                ("Southwest Chicken Tacos",  dbFeaturedImages.Count > 0 ? dbFeaturedImages[3 % dbFeaturedImages.Count].Url : FallbackFeaturedImageUrls[3]),
                ("Loaded Queso Nachos",      dbFeaturedImages.Count > 0 ? dbFeaturedImages[4 % dbFeaturedImages.Count].Url : FallbackFeaturedImageUrls[4]),
                ("The Taco Trio",            dbFeaturedImages.Count > 0 ? dbFeaturedImages[5 % dbFeaturedImages.Count].Url : FallbackFeaturedImageUrls[5]),
                ("Caribbean Carne Tacos",    dbFeaturedImages.Count > 0 ? dbFeaturedImages[6 % dbFeaturedImages.Count].Url : FallbackFeaturedImageUrls[6]),
                ("Sugar Cinnamon Churros",   dbFeaturedImages.Count > 0 ? dbFeaturedImages[7 % dbFeaturedImages.Count].Url : FallbackFeaturedImageUrls[7])
            };

            // ── Load featured products from DB ────────────────────────────────
            var dbProducts = (await Task.Run(() => m_Catalog.GetAllProducts()))
                .Where(p => p.IsActive)
                .Take(8)
                .ToList();

            for (var i = 0; i < dbProducts.Count; i++)
            {
                var p = dbProducts[i];
                var img = fallbackFeaturedItems[i % fallbackFeaturedItems.Length].Url;
                FeaturedItems.Add(new FeaturedCardItem(p, p.Name, img));
            }

            foreach (var fallback in fallbackFeaturedItems)
            {
                if (FeaturedItems.Count >= 8) break;
                if (FeaturedItems.Any(x => string.Equals(x.Name, fallback.Name, StringComparison.OrdinalIgnoreCase)))
                    continue;
                FeaturedItems.Add(new FeaturedCardItem(null, fallback.Name, fallback.Url));
            }
        }
        catch (Exception ex)
        {
            m_Log.CriticalEntry(await CurrentUserNameAsync(), ex.ToString(), CurrentPath);
            throw;
        }
    }

    private async Task ScrollCarouselAsync(int delta)
    {
        await JS.InvokeVoidAsync("ttScrollContainer", "tt-featured-track", delta);
    }

    private Task QuickAddFeaturedAsync(FeaturedCardItem item)
    {
        if (item.Product is not null)
        {
            if (!MNU_Availability.IsAvailableAt(
                    item.Product.AvailableFrom, item.Product.AvailableTo, DateTime.Now.TimeOfDay))
            {
                m_ToastMessage = $"{item.Name} is not available right now.";
                StateHasChanged();
                _ = ClearToastLaterAsync();
                return Task.CompletedTask;
            }

            m_Cart.AddProduct(item.Product, 1, null, 0m);
            m_ToastMessage = $"Added {item.Name} to cart";
            StateHasChanged();
            _ = ClearToastLaterAsync();
            return Task.CompletedTask;
        }

        Navigation.NavigateTo(Navigator.CustomerMenu);
        return Task.CompletedTask;
    }

    private async Task ClearToastLaterAsync()
    {
        await Task.Delay(3200);
        m_ToastMessage = null;
        await InvokeAsync(StateHasChanged);
    }

    private void SelectLocation(int index)
    {
        m_SelectedLocationIndex = index;
        m_ShowHours = false;
    }

    private async Task PrevLocationAsync()
    {
        m_SelectedLocationIndex = (m_SelectedLocationIndex - 1 + Locations.Count) % Locations.Count;
        m_ShowHours = false;
        await JS.InvokeVoidAsync("ttScrollContainer", "tt-loc-tabs", -160);
    }

    private async Task NextLocationAsync()
    {
        m_SelectedLocationIndex = (m_SelectedLocationIndex + 1) % Locations.Count;
        m_ShowHours = false;
        await JS.InvokeVoidAsync("ttScrollContainer", "tt-loc-tabs", 160);
    }

    private void ToggleHoursView() => m_ShowHours = !m_ShowHours;

    private void OpenLightbox(GalleryPhoto photo) => m_LightboxPhoto = photo;
    private void CloseLightbox() => m_LightboxPhoto = null;

    private void OpenActionModal(string modal)
    {
        m_ActionModal = modal;
        m_InquirySubmitted = false;
    }

    private void CloseActionModal() => m_ActionModal = null;

    private string ActionModalTitle => m_ActionModal switch
    {
        "Catering" => "Catering & Events",
        "FoodTruck" => $"{AppConstants.CompanyName} Food Truck",
        "GiftCard" => "Explore Gift Cards",
        "App" => "Get Our Free App",
        _ => AppConstants.CompanyName
    };

    private void SubmitInquiry()
    {
        if (string.IsNullOrWhiteSpace(m_InquiryName))
            m_InquiryName = "Guest";
        m_InquirySubmitted = true;
    }

    public sealed record GalleryPhoto(string Title, string ImageUrl);
    public sealed record FeaturedCardItem(MNU_ProductListDTO? Product, string Name, string ImageUrl);
    public sealed record FaqItem(string Question, string Answer);
    public sealed record DayHours(DayOfWeek Day, string Label, string Hours);

    public sealed record LocationItem(
        string TabName,
        string FullName,
        string AddressLine1,
        string AddressLine2,
        string Phone,
        string PhoneHref,
        string Email)
    {
        public string DirectionsUrl =>
            $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(AddressLine1 + " " + AddressLine2)}";

        public string TodayHours => DateTime.Now.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday
            ? "11:00 AM - 3:00 AM"
            : "11:00 AM - 2:00 AM";

        public IReadOnlyList<DayHours> WeeklyHours { get; } =
        [
            new(DayOfWeek.Monday, "Monday", "11:00 AM - 2:00 AM"),
            new(DayOfWeek.Tuesday, "Tuesday", "11:00 AM - 2:00 AM"),
            new(DayOfWeek.Wednesday, "Wednesday", "11:00 AM - 2:00 AM"),
            new(DayOfWeek.Thursday, "Thursday", "11:00 AM - 2:00 AM"),
            new(DayOfWeek.Friday, "Friday", "11:00 AM - 3:00 AM"),
            new(DayOfWeek.Saturday, "Saturday", "11:00 AM - 3:00 AM"),
            new(DayOfWeek.Sunday, "Sunday", "11:00 AM - 2:00 AM")
        ];
    }
}
