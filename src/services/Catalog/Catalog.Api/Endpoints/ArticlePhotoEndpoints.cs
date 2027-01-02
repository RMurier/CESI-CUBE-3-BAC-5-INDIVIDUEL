using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Endpoints;

public static class ArticlePhotoEndpoints
{
    private sealed record ServedPhoto(string ContentType, byte[] Data);

    public static void MapArticlePhotoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/articles/{articleId:guid}/photos/{photoId:guid}", (
            Guid articleId, Guid photoId, HttpContext http, CatalogDbContext db, CancellationToken cancellationToken) =>
        {
            // Aucune photo publique avant un verdict favorable, ni après un rejet ou un retrait.
            IQueryable<Article> visible = db.Articles
                .Where(a => a.Id == articleId && (a.Status == ArticleStatus.Published || a.Status == ArticleStatus.Sold));
            // Une photo ne change jamais, mais un article peut être retiré : cache court plutôt qu'immuable.
            return ServeAsync(visible, photoId, "public, max-age=300", http, db, cancellationToken);
        });
    }

    /// <summary>Photo d'un article quel que soit son statut : réservé aux routes protégées (administrateur, Moderation).</summary>
    public static Task<IResult> ServeForReviewAsync(
        Guid articleId, Guid photoId, HttpContext http, CatalogDbContext db, CancellationToken cancellationToken) =>
        ServeAsync(db.Articles.Where(a => a.Id == articleId), photoId, "private, no-store", http, db, cancellationToken);

    private static async Task<IResult> ServeAsync(
        IQueryable<Article> articles, Guid photoId, string cacheControl, HttpContext http, CatalogDbContext db, CancellationToken cancellationToken)
    {
        ServedPhoto? photo = await (
            from article in articles
            from metadata in article.Photos
            where metadata.Id == photoId
            join content in db.ArticlePhotoContents on metadata.Id equals content.PhotoId
            select new ServedPhoto(metadata.ContentType, content.Data)).AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if (photo is null) return Results.NotFound();

        http.Response.Headers.CacheControl = cacheControl;
        http.Response.Headers.XContentTypeOptions = "nosniff";
        return Results.Bytes(photo.Data, photo.ContentType);
    }
}
