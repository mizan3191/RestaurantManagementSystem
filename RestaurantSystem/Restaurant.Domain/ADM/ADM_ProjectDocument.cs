namespace Restaurant.Domain.ADM;

/// <summary>
/// Stores binary images for the Index landing page sections.
/// Each row represents one image slot identified by DocumentType.
/// </summary>
public class ADM_ProjectDocument : IRecordedEntity
{
    public int Id { get; set; }

    /// <summary>Section key — matches DocumentType constants.</summary>
    public string DocumentType { get; set; } = string.Empty;

    /// <summary>Display title / alt-text shown in the gallery.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Original file name, stored for reference.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>MIME type, e.g. image/jpeg.</summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>Raw image bytes stored in the database.</summary>
    public byte[] ImageData { get; set; } = Array.Empty<byte>();

    /// <summary>Ordering within the same DocumentType group (0-based).</summary>
    public int DisplayOrder { get; set; }

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }
}

/// <summary>
/// Keys that identify each landing-page image slot.
/// Must match the usage in Index.razor.cs and ADMDocumentList.razor.cs.
/// </summary>
public static class DocumentType
{
    // Single-image slots
    public const string Hero           = "Hero";
    public const string CateringBg     = "CateringBg";
    public const string CateringCard   = "CateringCard";
    public const string FoodTruckBg    = "FoodTruckBg";
    public const string FoodTruckCard  = "FoodTruckCard";

    // Gallery slots (multiple images per type, ordered by DisplayOrder)
    public const string FoodGallery     = "FoodGallery";
    public const string LocationGallery = "LocationGallery";

    // Featured items fallback images
    public const string FeaturedItem = "FeaturedItem";

    public static readonly string[] All =
    [
        Hero,
        CateringBg,
        CateringCard,
        FoodTruckBg,
        FoodTruckCard,
        FoodGallery,
        LocationGallery,
        FeaturedItem
    ];

    public static readonly Dictionary<string, string> Labels = new()
    {
        [Hero]           = "Hero Background",
        [CateringBg]     = "Catering Section — Background",
        [CateringCard]   = "Catering Section — Card Image",
        [FoodTruckBg]    = "Food Truck Section — Background",
        [FoodTruckCard]  = "Food Truck Section — Card Image",
        [FoodGallery]    = "Food Gallery",
        [LocationGallery]= "Location Gallery",
        [FeaturedItem]   = "Featured Items"
    };
}

/// <summary>Lightweight list row — no image bytes transferred.</summary>
public class ADM_ProjectDocumentListDTO
{
    public int Id { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; }
    public DateTime RecordedOn { get; set; }
}
