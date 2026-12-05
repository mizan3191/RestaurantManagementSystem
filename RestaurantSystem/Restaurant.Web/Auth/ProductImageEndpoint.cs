using Microsoft.EntityFrameworkCore;
using Restaurant.DataAccess.DbModel;

namespace Restaurant.Web.Auth;

/// <summary>
/// Serves product images stored as bytes in MNU_Products.ImageData.
/// Route: GET /api/product-image/{id}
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

            if (row?.ImageData is null || row.ImageData.Length == 0)
                return Results.NotFound();

            var contentType = string.IsNullOrWhiteSpace(row.ImageContentType)
                ? "image/jpeg"
                : row.ImageContentType;

            return Results.File(row.ImageData, contentType);
        });

        return endpoints;
    }
}
