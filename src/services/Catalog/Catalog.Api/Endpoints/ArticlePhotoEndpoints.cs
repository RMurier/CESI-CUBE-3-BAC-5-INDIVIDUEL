using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Endpoints;

public static class ArticlePhotoEndpoints
{
    private sealed record ServedPhoto(string ContentType, byte[] Data);

    public static void MapArticlePhotoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/articles/{articleId:guid}/photos/{photoId:guid}", async (
            Guid articleId, Guid photoId, HttpContext http, CatalogDbContext db, CancellationToken cancellationToken) =>
        {
            // Aucune photo servie avant un verdict favorable, ni après un rejet ou un retrait.
            ServedPhoto? photo = await (
                from article in db.Articles
                where article.Id == articleId && (article.Status == ArticleStatus.Published || article.Status == ArticleStatus.Sold)
                from metadata in article.Photos
                where metadata.Id == photoId
                join content in db.ArticlePhotoContents on metadata.Id equals content.PhotoId
                select new ServedPhoto(metadata.ContentType, content.Data)).AsNoTracking().SingleOrDefaultAsync(cancellationToken);
            if (photo is null) return Results.NotFound();

            // Une photo ne change jamais, mais un article peut être retiré : cache court plutôt qu'immuable.
            http.Response.Headers.CacheControl = "public, max-age=300";
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Bytes(photo.Data, photo.ContentType);
        });
    }
}
