using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;

namespace Restaurant.Web.Auth;

/// <summary>
/// Serves catalogue images that are stored as bytes in the database.
/// Routes:
///   GET /api/product-image/{id}  → MNU_Products.ImageData
///   GET /api/setmenu-image/{id}  → MNU_SetMenus.ImageData
/// </summary>
public static class ProductImageEndpoint
{
    public static IEndpointRouteBuilder MapProductImageEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/product-image/{id:int}", async (int id, IDbContextFactory<RestaurantDbConModel> factory) =>
        {
            await using var db = await factory.CreateDbContextAsync();
            var row = await db.MNU_Products
                .AsNoTracking()
                .Where(p => p.Id == id && p.ImageData != null)
                .Select(p => new { p.ImageData, p.ImageContentType })
                .FirstOrDefaultAsync();

            return ImageResult(row?.ImageData, row?.ImageContentType);
        });

        endpoints.MapGet("/api/setmenu-image/{id:int}", async (int id, IDbContextFactory<RestaurantDbConModel> factory) =>
        {
            await using var db = await factory.CreateDbContextAsync();
            var row = await db.MNU_SetMenus
                .AsNoTracking()
                .Where(s => s.Id == id && s.ImageData != null)
                .Select(s => new { s.ImageData, s.ImageContentType })
                .FirstOrDefaultAsync();

            return ImageResult(row?.ImageData, row?.ImageContentType);
        });

        return endpoints;
    }

    /// <summary>Turns stored bytes into a file response, falling back to JPEG.</summary>
    private static IResult ImageResult(byte[]? data, string? contentType)
    {
        if (data is null || data.Length == 0)
            return Results.NotFound();

        var resolved = string.IsNullOrWhiteSpace(contentType) ? "image/jpeg" : contentType;
        return Results.File(data, resolved);
    }
}
