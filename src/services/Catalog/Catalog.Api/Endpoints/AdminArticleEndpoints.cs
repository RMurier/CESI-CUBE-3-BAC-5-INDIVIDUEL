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
    DateTimeOffset SubmittedAt);

/// <summary>Back-office : vue de tous les articles quel que soit leur statut, et retrait d'un article.</summary>
public static class AdminArticleEndpoints
{
    public static void MapAdminArticleEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/admin/articles").RequireAuthorization(policy => policy.RequireRole("Admin"));

        group.MapGet("/", async (ArticleStatus? status, CatalogDbContext db, CancellationToken cancellationToken) =>
            await (
                from article in db.Articles.AsNoTracking()
                join shop in db.Shops.AsNoTracking() on article.ShopId equals shop.Id
                where status == null || article.Status == status
                orderby article.SubmittedAt descending
                select new AdminArticleView(
                    article.Id, shop.Id, shop.Name, shop.SellerId, article.Title, article.Price,
                    article.Status.ToString(), article.RejectionReason, article.SubmittedAt))
                .Take(500)
                .ToListAsync(cancellationToken));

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
}
