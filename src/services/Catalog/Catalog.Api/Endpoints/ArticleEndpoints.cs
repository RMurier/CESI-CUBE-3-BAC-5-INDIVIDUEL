using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Catalog.Api.Contracts;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Endpoints;

/// <summary>Catalogue public, et mise en vente par un vendeur.</summary>
public static class ArticleEndpoints
{
    public static void MapArticleEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/parcel-sizes", GetParcelSizes);
        app.MapGet("/commission-rate", GetCommissionRate);
        app.MapPost("/shops/{shopId:guid}/articles", SubmitToShop).RequireAuthorization().AddEndpointFilter<ActiveAccountFilter>();
        app.MapPost("/articles", Submit).RequireAuthorization().AddEndpointFilter<ActiveAccountFilter>();
        app.MapGet("/articles/mine", GetMine).RequireAuthorization();
        app.MapGet("/articles", Search);
        app.MapGet("/articles/recommended", GetRecommended).RequireAuthorization();
        app.MapGet("/articles/{id:guid}", GetOne);
        app.MapGet("/articles/{id:guid}/seller", GetSeller);
        app.MapPut("/articles/{id:guid}/price", UpdatePrice).RequireAuthorization();
    }

    private static IReadOnlyList<ParcelSize> GetParcelSizes() =>
        ParcelSize.All;

    // Le site annonce au vendeur ce qu'il gagnera : même taux que celui figé sur la commande.
    private static IResult GetCommissionRate() =>
        Results.Ok(new { rate = Order.CommissionRate });

    private static async Task<IResult> SubmitToShop(
        Guid shopId, CreateArticleRequest request, ClaimsPrincipal principal, CatalogDbContext db, IEventBus eventBus)
    {
        var shop = await db.Shops.FindAsync(shopId);
        if (shop is null) return Results.NotFound();
        if (shop.SellerId != CurrentUserId(principal)) return Results.Forbid();
        return await SubmitArticleAsync(shop, request, db, eventBus);
    }

    // Vente depuis le site : le vendeur ne voit pas de boutique, ses articles sont rangés sous son nom.
    private static async Task<IResult> Submit(CreateArticleRequest request, ClaimsPrincipal principal, CatalogDbContext db, IEventBus eventBus)
    {
        Guid sellerId = CurrentUserId(principal);
        string name = principal.FindFirstValue("display_name") ?? "Vendeur";
        Shop? shop = await db.Shops.Where(s => s.SellerId == sellerId && s.Name == name).OrderBy(s => s.CreatedAt).FirstOrDefaultAsync();
        if (shop is null)
        {
            // Enregistrée avec l'article : un article refusé ne laisse rien derrière lui.
            shop = new Shop { SellerId = sellerId, Name = name };
            db.Shops.Add(shop);
        }

        return await SubmitArticleAsync(shop, request, db, eventBus);
    }

    private static async Task<List<Article>> GetMine(ClaimsPrincipal principal, CatalogDbContext db)
    {
        Guid sellerId = CurrentUserId(principal);
        return await db.Articles.AsNoTracking()
            .Where(a => a.Status != ArticleStatus.Removed && db.Shops.Any(s => s.Id == a.ShopId && s.SellerId == sellerId))
            .Include(a => a.Photos.OrderBy(p => p.Position))
            .OrderByDescending(a => a.SubmittedAt)
            .ToListAsync();
    }

    private static async Task<List<Article>> Search([AsParameters] ArticleSearch search, CatalogDbContext db, CancellationToken cancellationToken) =>
        await search.Apply(db.Articles.Where(a => a.Status == ArticleStatus.Published))
            .Include(a => a.Photos.OrderBy(p => p.Position))
            .ToListAsync(cancellationToken);

    // Centres d'intérêt de la personne, gardés par Notification et transmis par le site. Jamais ses propres articles.
    private static async Task<List<Article>> GetRecommended(
        string[] keywords, ClaimsPrincipal principal, CatalogDbContext db, CancellationToken cancellationToken)
    {
        Guid userId = CurrentUserId(principal);
        return await ArticleSearch.Recommended(db, keywords)
            .Where(a => !db.Shops.Any(s => s.Id == a.ShopId && s.SellerId == userId))
            .Include(a => a.Photos.OrderBy(p => p.Position))
            .OrderByDescending(a => a.PublishedAt)
            .Take(4)
            .ToListAsync(cancellationToken);
    }

    // Un texte pas encore contrôlé, ou refusé, n'est lisible que par son vendeur.
    private static async Task<IResult> GetOne(Guid id, ClaimsPrincipal principal, CatalogDbContext db)
    {
        Guid? userId = principal.Identity?.IsAuthenticated == true ? CurrentUserId(principal) : null;
        Article? article = await db.Articles.Include(a => a.Photos.OrderBy(p => p.Position)).SingleOrDefaultAsync(a => a.Id == id
            && (a.Status == ArticleStatus.Published || a.Status == ArticleStatus.Sold
                || (a.Status != ArticleStatus.Removed && db.Shops.Any(s => s.Id == a.ShopId && s.SellerId == userId))));
        return article is null ? Results.NotFound() : Results.Ok(article);
    }

    // Appelé par Chat pour savoir à qui adresser un message (et par la page de l'article : données publiques).
    private static async Task<IResult> GetSeller(Guid id, CatalogDbContext db) =>
        await db.Articles
            .Where(a => a.Id == id && (a.Status == ArticleStatus.Published || a.Status == ArticleStatus.Sold))
            .Join(db.Shops, a => a.ShopId, s => s.Id, (a, s) => new ArticleSellerResponse(a.Title, s.SellerId, s.Name))
            .SingleOrDefaultAsync()
            is { } seller
                ? Results.Ok(seller with { Reputation = await ReviewEndpoints.ReadReputationAsync(db, seller.SellerId, CancellationToken.None) })
                : Results.NotFound();

    private static async Task<IResult> UpdatePrice(
        Guid id, UpdatePriceRequest request, ClaimsPrincipal principal, CatalogDbContext db, IEventBus eventBus)
    {
        Article? article = await db.Articles.Include(a => a.Photos.OrderBy(p => p.Position)).SingleOrDefaultAsync(a => a.Id == id);
        if (article is null or { Status: ArticleStatus.Removed }) return Results.NotFound();

        var owner = await db.Shops.Where(sh => sh.Id == article.ShopId).Select(sh => sh.SellerId).SingleAsync();
        if (owner != CurrentUserId(principal)) return Results.Forbid();

        if (article.Status == ArticleStatus.Sold) return Results.Conflict(new { message = "Cet article est vendu." });
        if (!MyArticleEndpoints.IsValidPrice(request.NewPrice)) return Results.BadRequest(new { message = "Prix invalide." });

        var previousPrice = article.Price;
        article.Price = request.NewPrice;
        await db.SaveChangesAsync();

        await eventBus.PublishAsync(new PriceChangedEvent(article.Id, article.Title, previousPrice, article.Price, DateTimeOffset.UtcNow));

        return Results.Ok(article);
    }

    private static async Task<IResult> SubmitArticleAsync(Shop shop, CreateArticleRequest request, CatalogDbContext db, IEventBus eventBus)
    {
        if (ArticlePhotoValidator.Validate(request.Photos) is { } photoError)
        {
            return Results.BadRequest(new { message = photoError });
        }

        if (ParcelSize.Find(request.ParcelSize) is not { } parcelSize)
        {
            return Results.BadRequest(new { message = "Choisissez une taille de colis." });
        }

        if (!await db.Categories.AnyAsync(c => c.Id == request.CategoryId))
        {
            return Results.BadRequest(new { message = "Catégorie introuvable." });
        }

        var article = new Article
        {
            ShopId = shop.Id,
            Title = request.Title,
            Description = request.Description,
            Price = request.Price,
            ShippingCost = parcelSize.ShippingCost,
            CategoryId = request.CategoryId,
        };
        db.AddPhotos(article, request.Photos!);

        db.Articles.Add(article);
        await db.SaveChangesAsync();

        await eventBus.PublishAsync(new ArticleSubmittedEvent(
            article.Id, shop.Id, shop.SellerId, article.Title, article.Description,
            article.Price, article.ShippingCost, article.SubmittedAt, [.. article.Photos.Select(p => p.Id)]));

        return Results.Created($"/articles/{article.Id}", article);
    }

    private static Guid CurrentUserId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}
