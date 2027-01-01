using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Endpoints;

/// <summary>Page publique d'un vendeur : son nom, ses notes et ses articles en vente. Ni email, ni achats.</summary>
public static class SellerEndpoints
{
    private const int MaxReviews = 50;

    public static void MapSellerEndpoints(this IEndpointRouteBuilder app) => app.MapGet("/sellers/{id:guid}", Get);

    private static async Task<IResult> Get(Guid id, CatalogDbContext db, CancellationToken cancellationToken)
    {
        List<Shop> shops = await db.Shops.AsNoTracking().Where(s => s.SellerId == id).OrderBy(s => s.CreatedAt).ToListAsync(cancellationToken);
        if (shops.Count == 0 || await db.DeletedUsers.AnyAsync(u => u.UserId == id, cancellationToken)) return Results.NotFound();

        List<Article> articles = await db.Articles.AsNoTracking()
            .Where(a => a.Status == ArticleStatus.Published && db.Shops.Any(s => s.Id == a.ShopId && s.SellerId == id))
            .Include(a => a.Photos.OrderBy(p => p.Position))
            .OrderByDescending(a => a.PublishedAt)
            .ToListAsync(cancellationToken);
        // Le titre n'est donné que pour ses ventes : ce que cette personne a acheté ne regarde qu'elle.
        List<SellerReview> reviews = await db.Reviews.AsNoTracking()
            .Where(r => r.SubjectId == id)
            .OrderByDescending(r => r.CreatedAt)
            .Take(MaxReviews)
            .Select(r => new SellerReview(
                r.Rating,
                db.Orders.Where(o => o.Id == r.OrderId && o.SellerId == id).Select(o => o.ArticleTitle).FirstOrDefault(),
                r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Results.Ok(new SellerResponse(
            id,
            shops[^1].Name,
            shops[0].CreatedAt,
            await db.Orders.CountAsync(o => o.SellerId == id && o.Status == OrderStatus.Paid, cancellationToken),
            await ReviewEndpoints.ReadReputationAsync(db, id, cancellationToken),
            reviews,
            articles));
    }
}

public sealed record SellerResponse(
    Guid Id, string Name, DateTimeOffset SellerSince, int SoldCount, Reputation Reputation, IReadOnlyList<SellerReview> Reviews, IReadOnlyList<Article> Articles);

/// <param name="ArticleTitle">Article vendu ; null quand la note a été reçue pour un achat.</param>
public sealed record SellerReview(int Rating, string? ArticleTitle, DateTimeOffset CreatedAt);
