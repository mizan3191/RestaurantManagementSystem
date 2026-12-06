namespace Restaurant.Domain.MENU;

public class MNU_Category : IRecordedEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }

    public ICollection<MNU_Product> Products { get; set; } = new List<MNU_Product>();
}

public class MNU_Product : IRecordedEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int CategoryId { get; set; }
    public string? ImageUrl { get; set; }
    public bool HasSize { get; set; }

    public byte[]? ImageData { get; set; }
    public string? ImageContentType { get; set; }

    /// <summary>Daily serving window start. Null means the product is available from midnight.</summary>
    public TimeSpan? AvailableFrom { get; set; }

    /// <summary>Daily serving window end. Null means the product is available until midnight.</summary>
    public TimeSpan? AvailableTo { get; set; }

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }

    public MNU_Category? Category { get; set; }
    public ICollection<MNU_ProductSize> Sizes { get; set; } = new List<MNU_ProductSize>();
}

public class MNU_ProductSize : IRecordedEntity
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string SizeName { get; set; } = "S";
    public decimal AdditionalPrice { get; set; }
    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }

    public MNU_Product? Product { get; set; }
}

public class MNU_Addon : IRecordedEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }
}

public class MNU_SetMenu : IRecordedEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public string? ImageUrl { get; set; }

    /// <summary>Raw image bytes, stored in the database the same way products are.</summary>
    public byte[]? ImageData { get; set; }

    /// <summary>MIME type of <see cref="ImageData"/> (e.g. "image/png").</summary>
    public string? ImageContentType { get; set; }

    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }

    public ICollection<MNU_SetMenuItem> Items { get; set; } = new List<MNU_SetMenuItem>();
}

public class MNU_SetMenuItem : IRecordedEntity
{
    public int Id { get; set; }
    public int SetMenuId { get; set; }
    public int ProductId { get; set; }
    public int Quantity { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public string? RecordedBy { get; set; }
    public DateTime RecordedOn { get; set; }

    public MNU_SetMenu? SetMenu { get; set; }
    public MNU_Product? Product { get; set; }
}

public class MNU_ProductListDTO
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public bool HasSize { get; set; }
    public bool IsActive { get; set; }
    public bool HasImage { get; set; }
    public TimeSpan? AvailableFrom { get; set; }
    public TimeSpan? AvailableTo { get; set; }

    public bool HasAvailabilityWindow => AvailableFrom.HasValue || AvailableTo.HasValue;

    public string AvailabilityWindowLabel =>
        MNU_Availability.DescribeWindow(AvailableFrom, AvailableTo);

    public bool IsAvailableNow =>
        MNU_Availability.IsAvailableAt(AvailableFrom, AvailableTo, DateTime.Now.TimeOfDay);
}

public class MNU_SetMenuListDTO
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int ItemCount { get; set; }
    public bool IsActive { get; set; }
    public bool HasImage { get; set; }
}

/// <summary>
/// One product inside a set menu, with how many pieces of it the combo contains.
/// Used by the customer menu to spell out what a combo actually includes.
/// </summary>
public class MNU_SetMenuContentDTO
{
    public int SetMenuId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }

    /// <summary>Display label, e.g. "BBQ Chicken Burger × 2".</summary>
    public string Label => Quantity > 1 ? $"{ProductName} × {Quantity}" : ProductName;
}
