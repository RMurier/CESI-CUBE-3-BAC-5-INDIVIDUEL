using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Catalog.Api.Payments;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Endpoints;

public sealed record AdminArticleView(
    Guid Id,
    Guid ShopId,
    string ShopName,
    Guid SellerId,
    string Title,
    decimal Price,
    string Status,
    string? RejectionReason,
    DateTimeOffset SubmittedAt,
    string Description,
    string? ReviewReason,
    List<Guid> PhotoIds);

/// <summary>Back-office : tous les articles quel que soit leur statut, décision sur ceux que le contrôle n'a pas pu trancher, et retrait.</summary>
public static class AdminArticleEndpoints
{
    public static void MapAdminArticleEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/admin/articles").RequireAuthorization(policy => policy.RequireRole("Admin"));

        group.MapGet("/", async (ArticleStatus? status, bool? toReview, CatalogDbContext db, CancellationToken cancellationToken) =>
            await (
                from article in db.Articles.AsNoTracking()
                join shop in db.Shops.AsNoTracking() on article.ShopId equals shop.Id
                where status == null || article.Status == status
                where toReview != true || (article.Status == ArticleStatus.PendingReview && article.ReviewReason != null)
                orderby article.SubmittedAt descending
                select new AdminArticleView(
                    article.Id, shop.Id, shop.Name, shop.SellerId, article.Title, article.Price,
                    article.Status.ToString(), article.RejectionReason, article.SubmittedAt, article.Description, article.ReviewReason,
                    article.Photos.OrderBy(p => p.Position).Select(p => p.Id).ToList()))
                .Take(500)
                .ToListAsync(cancellationToken));

        group.MapGet("/{articleId:guid}/photos/{photoId:guid}", ArticlePhotoEndpoints.ServeForReviewAsync);

        group.MapPost("/{id:guid}/approve", async (Guid id, CatalogDbContext db, ArticleReview review, CancellationToken cancellationToken) =>
            await review.ApproveAsync(id, AwaitingDecision(db, id), cancellationToken) ? Results.NoContent() : AlreadyDecided());

        group.MapPost("/{id:guid}/reject", async (Guid id, CatalogDbContext db, CancellationToken cancellationToken) =>
            await ArticleReview.RejectAsync(AwaitingDecision(db, id), null, cancellationToken) ? Results.NoContent() : AlreadyDecided());

        group.MapPost("/{id:guid}/remove", async (Guid id, CatalogDbContext db, PendingOrderCanceller orders, CancellationToken cancellationToken) =>
        {
            Article? article = await db.Articles.FindAsync([id], cancellationToken);
            if (article is null) return Results.NotFound();
            if (article.Status == ArticleStatus.Sold)
            {
                return Results.Conflict(new { message = "Un article vendu ne peut pas être retiré (commande payée associée)." });
            }

            article.Status = ArticleStatus.Removed;
            await orders.CancelForArticlesAsync([article.Id], cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        });
    }

    private static IQueryable<Article> AwaitingDecision(CatalogDbContext db, Guid id) =>
        db.Articles.Where(a => a.Id == id && a.Status == ArticleStatus.PendingReview && a.ReviewReason != null);

    private static IResult AlreadyDecided() => Results.Conflict(new { message = "Cet article n'attend plus de décision. Rechargez la page." });
}
