using Restaurant.DataAccess.Ifaces.ADM;

namespace Restaurant.Web.Auth;

/// <summary>
/// Serves project document images stored as bytes in the database.
/// Route: GET /api/document-image/{id}
/// Returns the raw bytes with the stored content-type so <img src="..."> works directly.
/// </summary>
public static class DocumentImageEndpoint
{
    public static IEndpointRouteBuilder MapDocumentImageEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/document-image/{id:int}", (int id, IADMProjectDocument docs) =>
        {
            var result = docs.GetImageData(id);
            if (result is null)
                return Results.NotFound();

            var (data, contentType) = result.Value;
            return Results.File(data, contentType);
        });

        return endpoints;
    }
}
